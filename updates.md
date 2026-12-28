# Simulator Consolidation and Modernization Plan

## Purpose

This document describes staged work to consolidate the shared simulator code, clean up duplicated or legacy implementations, and standardize behavior across Alpaca, COM proxy, and COM local-server hosts.

The plan is intentionally incremental. It preserves public ASCOM behavior and profile compatibility while replacing implementation divergence with shared, tested components.

## Current Architecture

The repository has three distinct implementation layers:

1. **Device implementations**
   - Filter wheel, focuser, rotator, dome, switch, safety monitor, observing conditions, and cover/calibrator derive from `OmniSim.BaseDriver.Driver`.
   - Camera and Telescope implement their ASCOM interfaces directly and do not currently use `OmniSim.BaseDriver.Driver`.
   - Several drivers have an additional hardware/state class, such as `FilterWheelHardware`, `DomeHardware`, `RotatorHardware`, `TelescopeHardware`, and `OCSimulator`.

2. **Shared base code**
   - `OmniSim.BaseDriver` provides connection state, timer-based connection, logging, profile access, interface-version checks, command logging, and default ASCOM members.
   - `OmniSim.Tools` provides the `ISimulation` contract and Alpaca device identity contract.

3. **Host adapters**
   - Alpaca exposes device implementations through ASP.NET controllers and `DeviceManager`.
   - `OmniSimCOMProxy` adapts the common `IAscomDeviceV2` interface to COM.
   - `ASCOM.COM.LocalServer` has its own COM local-server base driver.

The main modernization gap is that `OmniSim.BaseDriver` is not yet the complete common implementation for every device, and settings/reset behavior is not yet uniform.

## Key Findings

### Base driver and command behavior

- `OmniSim.BaseDriver.Driver` already centralizes `Connected`, `Connecting`, connection timers, logging, unique IDs, XML profiles, supported interface checks, command wrappers, setup dialogs, and default command/action exceptions.
- The base constructor logs the device type as `FilterWheel` for every derived device. It should use `DeviceName` or `DeviceTypes`.
- Connection state and timer behavior are public and mutable. A protected connection implementation would reduce misuse and make connection cleanup/testability more consistent.
- `ProcessCommand` is repeated for generic and void operations, but is otherwise a good central place for timing, interface-level checks, and logging.
- `Dispose` currently delegates to `Connected = false` instead of owning a complete resource/disposal lifecycle.
- `Description`, `DriverInfo`, `InterfaceVersion`, `Name`, and `DeviceState` are virtual placeholders. This is useful for interface compliance but does not provide a standard fallback or metadata model.

### Incomplete migration

- Camera and Telescope do not inherit the base driver.
- Their constructors repeat unique-ID creation and logging implemented in `OmniSim.BaseDriver.Driver`.
- They implement connection, metadata, reset, XML-profile, and dispose behavior independently.
- Their project files currently do not reference `OmniSim.BaseDriver`, while the modernized projects do.
- Moving them to the base must be done carefully because they also contain complex legacy state and hardware simulation code.

### Settings implementation is inconsistent

- `Setting<T>` and profile extensions provide typed access for string, float, double, bool, int, and short values.
- Some devices use `Setting<T>` directly, while Dome, CoverCalibrator, Switch, observing conditions, Telescope, and Camera retain custom profile code.
- `GetSettingsProperties` and `SettingAttribute` use reflection/string matching or attribute lookup that can be replaced by one robust settings registry.
- `SetSettingDefault` and `GetSettingReturningDefault` are implemented by manual overloads rather than a small, validated conversion/serialization layer.
- Setting keys are inconsistent: examples include `"InterfaceVersion"`, `"Maximum Brightness"`, `"Calibrator Initialisation State"`, and `"NumSwitches"`.
- Space-containing keys are lowercased only by the API generator, and API route names are therefore affected by naming and key sanitation.
- Duplicate writes and loads exist (for example, `CanStepSize` is written twice in the focuser implementation).
- Defaults are often represented only in constructors or field initializers and are not always restored uniformly.
- `ResetSettings`/`ResetProfile` behavior differs:
  - Base driver clears the profile and calls `LoadSettings`.
  - Dome hides the base implementation with `new`.
  - Rotator resets through `RotatorHardware.ResetProfile`.
  - Telescope resets through `TelescopeHardware.ClearProfile`.
  - Camera clears its profile without reloading all initialization state.
  - Switch and observing conditions reset custom profile structures.
- `DriverManager.Reset` contains a separate reset branch for every device and has special handling for Rotator.

### Settings API

- The old generated per-setting controllers were replaced by the runtime `SettingsController`.
- Settings are discovered from the device's shared `SettingRegistry`, avoiding generated route churn.

### Host adaptation duplication

- `ASCOM.COM.LocalServer/Drivers/BaseDriver.cs` and `OmniSimCOMProxy/Drivers/BaseDriver.cs` contain nearly the same forwarding implementation.
- `DeviceState` conversion is duplicated and contains the same common conversion logic.
- Setup-dialog behavior is duplicated and differs by host.
- COM host behavior would benefit from a shared adapter utility rather than maintaining two separate forwarding bases.

### Driver cleanup and compliance risks

- The repository contains TODO/template text and legacy nonstandard options in implemented drivers.
- Not-connected behavior is inconsistent. Most devices use `NotConnectedException`, but there are also ad hoc checks and messages.
- Capability checks (`Can...`) and unsupported members use several exception forms and helper implementations.
- Several devices contain no-op or placeholder Action, Command, and setup implementations.
- Legacy hardware classes and current Alpaca wrapper classes sometimes store and mutate the same state in different places.
- Telescope and Camera contain large legacy implementations with custom timers, ranges, and exception handling that make a base-class migration more likely to expose subtle behavior differences.
- No dedicated test project was found. Consolidation without a test harness would make interface, profile, and reset changes difficult to verify.

## Consolidation Stages

### Stage 0 status

Complete: a dedicated `OmniSim.Tests` project is included in the solution and covers the initial base-driver baseline for unique IDs, profile reset/export, connection timing, not-connected behavior, interface checks, unsupported actions, logging-level persistence, and culture-invariant settings.

### Stage 1 status

Complete: `OmniSim.BaseDriver.Driver` now provides safe metadata and device-state fallbacks, actual derived-type driver-version assembly reporting, null-safe logging/profile access, unique-ID preservation on reset, and deterministic connection timer cancellation/disposal. The Stage 0 test suite was expanded for these behaviors.

### Stage 2 status - Telescope

Complete: Telescope now derives from `OmniSim.BaseDriver.Driver`, uses the base unique-ID/profile infrastructure, and delegates connection/disconnection timing and disposal lifecycle to the shared timer. Telescope-specific movement and hardware state remain in `TelescopeHardware`. Tests cover inherited identity/reset and connect/disconnect behavior.

### Stage 2 status - Camera

Complete: Camera now derives from `OmniSim.BaseDriver.Driver`, uses shared unique-ID, reset, connection, and disposal infrastructure, and retains its legacy image/cooler state implementation. The ImageSharp dependency was removed and custom JPEG decoding now uses `System.Drawing.Bitmap` from `System.Drawing.Common`.

### Stage 3 status

Complete: `OmniSim.BaseDriver` now includes a typed `SettingRegistry`, generic setting aliases, range/custom validation, culture-invariant conversion, enum/date support, legacy alias migration, and profile load/save/reset operations. `SettingsHelpers` now uses robust generic-type reflection instead of string matching. Shared base reset behavior writes registered defaults while preserving the unique ID.

### Stage 4 status

Complete: `DriverManager.Reset` now resets every loaded `ISimulation` through one device-independent lifecycle. Dome and Rotator no longer use separate reset implementations, and both register their hardware settings with the shared base registry. Filter wheel, focuser, safety monitor, observing conditions, switch, and cover/calibrator now register typed settings where available. The settings generator now writes deterministic output, sanitizes setting keys consistently, resolves the repository root, and supports `--check` for stale generated controllers.

### Telescope and Camera typed settings migration

Camera now registers typed settings for interface/camera dimensions, sensor and Bayer configuration, exposure and sub-exposure capabilities, custom-image options, and cooler behavior. Telescope now registers typed settings for alignment, optics, refraction, geography, slew rate, park position, and startup mode. Both devices use the shared registry for profile load/save/reset and retain legacy profile keys for compatibility.

### Stage 5 status

Complete: a shared `netstandard2.0` `OmniSim.COMAdapter` project now owns common COM forwarding and COM `StateValue` conversion. Both proxy and local-server base drivers delegate forwarding and state conversion to this adapter, leaving setup dialog behavior host-specific. The adapter project is included in the solution and has focused forwarding tests.

### Stage 6 status

Complete: legacy template comments and duplicate unique-ID implementations were removed from Telescope, Camera-related wrappers, Dome, Focuser, CoverCalibrator, Rotator, SafetyMonitor, Switch, and Observing Conditions. Camera no longer hides the base connection check. Dome no longer duplicates the base profile field or unique-ID key. Dome, CoverCalibrator, Switch, and Observing Conditions now override inherited base members instead of hiding them. Generated settings output now uses corrected generated-file headers.

### Major settings API update

The generated per-setting controllers and `OmniSim.SettingsAPIGenerator` project were removed. A generic runtime `SettingsController` now provides list, get, put, bulk-put, and reset operations under `simulator/v1/{deviceType}/{DeviceNumber}/settings`. It exposes the shared setting registry and preserves the existing profile keys through aliases.

The legacy device reset routes and checked-in generated per-setting routes are removed. Swagger now exposes the generic settings routes and their JSON setting metadata/update models.

### Stage 7 status

Complete: shared setting key constants and the default 1500 ms connect delay are centralized in `OmniSim.BaseDriver`. Unique ID, logging level, connect delay, and interface version now use the shared names. Standard not-connected messages and the shared device reset/identity behavior are consistent. Derived devices retain their existing interface-specific ranges and defaults.

### Stage 0: Establish a baseline

Create a minimal testable baseline before moving code:

1. Add a dedicated simulator test project.
2. Test shared behavior directly through `OmniSim.BaseDriver.Driver` or a small derived test driver.
3. Cover:
   - Default and persisted unique IDs.
   - Profile load, save, clear, and reset.
   - Connection and disconnection state.
   - Connection delay and timer behavior.
   - Interface-version checks.
   - Not-connected exceptions.
   - Command/action unsupported behavior.
   - XML profile export.
4. Use the ASCOM Conformance Checker and Alpaca/COM smoke tests as validation gates.

**Exit criteria:** Baseline tests and command-line smoke tests are recorded and passing before class hierarchy changes.

### Stage 1: Complete the base-driver contract

Strengthen `OmniSim.BaseDriver.Driver` without changing derived implementations yet:

1. Make `DeviceName`, `DeviceType`, metadata, interface version, and supported actions explicit contracts.
2. Provide a standard metadata model or protected virtual defaults for `Name`, `Description`, and `DriverInfo`.
3. Fix base logging to use the actual derived device name/type instead of hard-coded FilterWheel text.
4. Encapsulate connection:
   - Protect the timer and connection lifecycle.
   - Add cancellation/disposal cleanup.
   - Separate immediate state change from simulated connection delay.
   - Define whether asynchronous connection exceptions are reported consistently.
5. Standardize `CheckConnected`, `CheckSupportedInterface`, `ProcessCommand`, and unsupported-method helpers.
6. Implement a deterministic `Dispose` contract that disconnects and releases timers/resources.
7. Add consistent `DeviceState` timestamp/state behavior for supported V3+ devices.

**Exit criteria:** Base behavior is versioned, inherited behavior is predictable, and existing derived devices pass their baseline tests unchanged.

### Stage 2: Move Camera and Telescope onto the base

Migrate one legacy device at a time, starting with the smaller/simpler side effects:

1. Add `OmniSim.BaseDriver` references to Camera and Telescope projects.
2. Derive Camera and Telescope from the base driver while retaining their existing interface implementations.
3. Replace constructor-specific unique-ID, logging, profile, and disposal code with base operations.
4. Move or delegate connection state to the base while preserving legacy hardware state where needed.
5. Override only metadata, interface version, supported actions, and device-specific command behavior.
6. Keep legacy hardware classes for domain state and movement algorithms; do not duplicate connection or profile infrastructure.
7. Run all camera and telescope interface tests and conformance checks after each migration.

**Exit criteria:** Camera and Telescope use the base for all cross-device infrastructure and implement only device-specific behavior.

### Stage 3: Introduce a complete settings model

Replace reflection-by-property-name and manual load/save blocks with one settings system:

1. Define a settings container/registry that owns:
   - Stable key.
   - Display name/description.
   - Default value.
   - Runtime value.
   - Validation.
   - Persistence type.
   - Read-only/status metadata if required.
2. Use a generic `Setting<T>` implementation with safe conversion and culture-invariant serialization.
3. Replace manual overloads with validated `Get`, `Set`, `Reset`, and `Save` operations.
4. Support enums and range constraints, not only string conversion.
5. Define standardized key naming and migration:
   - Preserve existing keys as legacy aliases.
   - Add canonical keys for new or ambiguous settings.
   - Prefer lowercase or snake-case only if route compatibility is intentionally changed.
6. Normalize reset behavior:
   - Clear profile.
   - Recreate defaults.
   - Reload runtime state.
   - Preserve `UniqueID` and device identity unless a full reset explicitly requests otherwise.
7. Require settings to publish their API description instead of relying on `Activator.CreateInstance` and reflection strings.

**Exit criteria:** Each device declares all persistent settings in one registry and profile reset/load/save has the same lifecycle.

### Stage 4: Reduce settings implementation and API duplication

Update devices and UI/API surfaces after the settings registry exists:

1. Replace manual `LoadSettings`, `SaveProfile`, `ReadProfile`, and `WriteProfile` blocks with registry operations where practical.
2. Split static defaults from mutable runtime state.
3. Remove duplicate setting writes and inconsistent fallback logic.
4. Replace custom Dome reset hiding and Rotator-specific reset handling with the base reset lifecycle.
5. Make `DriverManager.Reset` device-independent using `ISimulation.ResetSettings`.
6. Rework `OmniSim.SettingsAPIGenerator`:
   - Generate from the settings registry rather than concrete type/property reflection.
   - Emit deterministic output.
   - Add a regeneration check or build-time validation.
   - Replace route/key derivation with one canonical route-name function.
   - Remove misleading “auto-generated” manual edit assumptions.
7. Add runtime settings endpoints only after preserving existing routes or explicitly documenting migrations.

**Exit criteria:** Every persistent setting has one declaration, one load/save path, and one reset path.

### Stage 5: Consolidate COM host adapters

Remove the duplicate COM base implementations:

1. Create a shared adapter project or shared source component for common forwarding behavior.
2. Centralize:
   - `IAscomDeviceV2` forwarding.
   - Supported-actions conversion.
   - StateValue conversion.
   - Disposal.
   - Setup-dialog fallback behavior.
3. Keep host-specific differences isolated to COM registration, Windows setup UI, and platform details.
4. Remove broad/empty `catch` blocks unless there is a documented COM/Windows UI reason.

**Exit criteria:** COM proxy and local server have thin device classes and share common forwarding/metadata behavior.

### Stage 6: Clean up device implementations

Clean domain code after shared infrastructure is stable:

1. Remove TODO/template comments and unused legacy helpers.
2. Standardize names and spelling in public metadata, setting keys, and logs.
3. Normalize capability checks and ASCOM exception types.
4. Standardize not-connected checks and error messages.
5. Replace custom command/action implementations with shared unsupported behavior.
6. Separate hardware simulation state from wrapper/protocol state.
7. Remove no-op interfaces and `new`/`hide` methods unless a compatibility reason is documented.
8. Validate all public ASCOM properties and methods against the correct interface version.

**Exit criteria:** Device wrappers contain protocol and device-specific behavior only; infrastructure is centralized.

### Stage 7: Standardize behavior and settings

Create repository-wide conventions and apply them to every device:

1. A single connection delay setting name and range.
2. A single interface-version setting name and validation policy.
3. A single logging-level setting source and profile key.
4. A single unique-ID key and generation policy.
5. Standard reset semantics:
   - Runtime values reset to defaults.
   - Identity remains stable.
   - Profiles are reloaded or rewritten deterministically.
6. Standard names for `Name`, `Description`, `DriverInfo`, `DeviceName`, and logs.
7. Standard ASCOM exception and range validation helpers.
8. Standard settings descriptions and route names.

**Exit criteria:** A settings or behavior change can be made in the shared implementation without per-device manual changes.

### Stage 8: Automated verification and documentation

Before declaring the consolidation complete:

1. Add unit tests for every shared component.
2. Add per-device tests for load/save/reset, capabilities, connection, and interface version.
3. Add integration smoke tests for Alpaca controller registration and representative COM forwarding.
4. Add profile migration tests for existing keys and default values.
5. Add a settings generation check that fails on stale generated files.
6. Add ASCOM Conformance Checker coverage for all device types.
7. Update project READMEs and remove roadmap items that are completed.

**Exit criteria:** Shared behavior is covered by automated tests and the repository is free of stale generated settings or undocumented migrations.

### Stage 8 status

Complete: unit coverage now includes shared base lifecycle, settings registry conversion/validation/aliases, profile migration/reset behavior, Camera and Telescope save/load/reset, and COM adapter forwarding/state conversion. A generic settings-controller smoke test verifies route registration and operations. Docker build/runtime images now use .NET 10, and the READMEs document the generic settings API and remaining verification work.

## Recommended Implementation Order

1. Add shared tests and baseline smoke tests.
2. Improve `OmniSim.BaseDriver.Driver`.
3. Move Camera and Telescope to the base.
4. Add the settings registry and migration support.
5. Rework settings generation and reset behavior.
6. Consolidate COM adapters.
7. Remove legacy TODOs and inconsistent exception/validation code.
8. Complete documentation and conformance verification.

## Per-Device Migration Checklist

For each Camera, Telescope, Dome, Filter Wheel, Focuser, Rotator, Switch, Safety Monitor, Observing Conditions, and Cover/Calibrator implementation:

- [ ] Derives from or otherwise delegates to shared base infrastructure.
- [ ] Uses shared unique-ID handling.
- [ ] Uses shared profile load/save/reset behavior.
- [ ] Uses shared connection delay and timer behavior.
- [ ] Uses shared command/action/logging and exception behavior.
- [ ] Declares settings in one registry.
- [ ] Preserves legacy profile keys during migration.
- [ ] Implements interface metadata consistently.
- [ ] Implements `DeviceState` consistently where supported.
- [ ] Implements deterministic `Dispose` behavior.
- [ ] Has load/reset/save tests.
- [ ] Passes relevant Conformance Checker checks.
- [ ] Has Alpaca and COM smoke-test coverage.
