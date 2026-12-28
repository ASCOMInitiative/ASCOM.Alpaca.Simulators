#nullable enable
using ASCOM.Alpaca;
using ASCOM.Common;
using ASCOM.Common.Alpaca;
using ASCOM.Simulators;
using Microsoft.AspNetCore.Mvc;
using OmniSim.BaseDriver;
using Swashbuckle.AspNetCore.Annotations;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.Json;

namespace ASCOM.Alpaca.Simulators
{
    [ServiceFilter(typeof(AuthorizationFilter))]
    [ApiController]
    [Route("simulator/v1/{deviceType}/{DeviceNumber}/settings")]
    [ApiExplorerSettings(GroupName = "OmniSim")]
    public class SettingsController : Controller
    {
        [HttpGet]
        [Produces("application/json")]
        public ActionResult<SettingsResponse> GetAll(
            [Required][SwaggerSchema("Device type: camera, covercalibrator, dome, filterwheel, focuser, observingconditions, rotator, safetymonitor, switch, or telescope", Format = "string")] string deviceType,
            [Required][SwaggerSchema(Strings.DeviceIDDescription, Format = "uint32")] uint DeviceNumber,
            [SwaggerSchema(Strings.ClientIDDescription, Format = "uint32")] uint ClientID = 0,
            [SwaggerSchema(Strings.ClientTransactionIDDescription, Format = "uint32")] uint ClientTransactionID = 0)
        {
            return Execute(deviceType, DeviceNumber, ClientID, ClientTransactionID, (provider, _) =>
            {
                var values = provider.SettingsMetadata
                    .Select(setting => SettingDto.FromSetting(setting))
                    .ToArray();
                return Success(ClientID, ClientTransactionID, values);
            });
        }

        [HttpGet("{key}")]
        [Produces("application/json")]
        public ActionResult<SettingsResponse> Get(
            [Required][SwaggerSchema("Device type", Format = "string")] string deviceType,
            [Required][SwaggerSchema(Strings.DeviceIDDescription, Format = "uint32")] uint DeviceNumber,
            [Required][SwaggerSchema("Canonical setting key", Format = "string")] string key,
            [SwaggerSchema(Strings.ClientIDDescription, Format = "uint32")] uint ClientID = 0,
            [SwaggerSchema(Strings.ClientTransactionIDDescription, Format = "uint32")] uint ClientTransactionID = 0)
        {
            return Execute(deviceType, DeviceNumber, ClientID, ClientTransactionID, (provider, _) =>
            {
                var setting = provider.FindSetting(key);
                if (setting == null)
                    return Failure(ClientID, ClientTransactionID, $"Unknown setting '{key}'.");

                return Success(ClientID, ClientTransactionID, SettingDto.FromSetting(setting));
            });
        }

        [HttpPut("{key}")]
        [Produces("application/json")]
        [Consumes("application/json")]
        public ActionResult<SettingsResponse> Put(
            [Required][SwaggerSchema("Device type", Format = "string")] string deviceType,
            [Required][SwaggerSchema(Strings.DeviceIDDescription, Format = "uint32")] uint DeviceNumber,
            [Required][SwaggerSchema("Canonical setting key", Format = "string")] string key,
            [FromBody] SettingUpdate update,
            [FromQuery][SwaggerSchema(Strings.ClientIDDescription, Format = "uint32")] uint ClientID = 0,
            [FromQuery][SwaggerSchema(Strings.ClientTransactionIDDescription, Format = "uint32")] uint ClientTransactionID = 0)
        {
            return Execute(deviceType, DeviceNumber, ClientID, ClientTransactionID, (provider, simulation) =>
            {
                if (!provider.TrySetSetting(key, update?.Value, out var setting, out var error))
                    return Failure(ClientID, ClientTransactionID, error ?? $"Failed to update setting '{key}'.");

                if (!provider.SaveSettingsToProfile(out var saveErrors))
                    return Failure(ClientID, ClientTransactionID, string.Join("; ", saveErrors));

                simulation.LoadSettings();
                return Success(ClientID, ClientTransactionID, SettingDto.FromSetting(setting!));
            });
        }

        [HttpPut]
        [Produces("application/json")]
        [Consumes("application/json")]
        public ActionResult<SettingsResponse> PutBulk(
            [Required][SwaggerSchema("Device type", Format = "string")] string deviceType,
            [Required][SwaggerSchema(Strings.DeviceIDDescription, Format = "uint32")] uint DeviceNumber,
            [FromBody] Dictionary<string, JsonElement> updates,
            [FromQuery][SwaggerSchema(Strings.ClientIDDescription, Format = "uint32")] uint ClientID = 0,
            [FromQuery][SwaggerSchema(Strings.ClientTransactionIDDescription, Format = "uint32")] uint ClientTransactionID = 0)
        {
            return Execute(deviceType, DeviceNumber, ClientID, ClientTransactionID, (provider, simulation) =>
            {
                if (updates == null || updates.Count == 0)
                    return Failure(ClientID, ClientTransactionID, "At least one setting update is required.");

                foreach (var pair in updates)
                {
                    if (!provider.TrySetSetting(pair.Key, pair.Value, out _, out var error))
                        return Failure(ClientID, ClientTransactionID, error ?? $"Failed to update setting '{pair.Key}'.");
                }

                if (!provider.SaveSettingsToProfile(out var saveErrors))
                    return Failure(ClientID, ClientTransactionID, string.Join("; ", saveErrors));

                simulation.LoadSettings();
                var values = provider.SettingsMetadata
                    .Where(setting => updates.Keys.Any(key => string.Equals(key, setting.Key, StringComparison.OrdinalIgnoreCase)))
                    .Select(setting => SettingDto.FromSetting(setting))
                    .ToArray();
                return Success(ClientID, ClientTransactionID, values);
            });
        }

        [HttpPut("reset")]
        [Produces("application/json")]
        public ActionResult<SettingsResponse> Reset(
            [Required][SwaggerSchema("Device type", Format = "string")] string deviceType,
            [Required][SwaggerSchema(Strings.DeviceIDDescription, Format = "uint32")] uint DeviceNumber,
            [SwaggerSchema(Strings.ClientIDDescription, Format = "uint32")] uint ClientID = 0,
            [SwaggerSchema(Strings.ClientTransactionIDDescription, Format = "uint32")] uint ClientTransactionID = 0)
        {
            return Execute(deviceType, DeviceNumber, ClientID, ClientTransactionID, (provider, simulation) =>
            {
                simulation.ResetSettings();
                var values = provider.SettingsMetadata
                    .Select(setting => SettingDto.FromSetting(setting))
                    .ToArray();
                return Success(ClientID, ClientTransactionID, values);
            });
        }

        private ActionResult<SettingsResponse> Execute(
            string deviceType,
            uint deviceNumber,
            uint clientId,
            uint clientTransactionId,
            Func<ISettingsProvider, ISimulation, SettingsResponse> operation)
        {
            try
            {
                if (!TryResolve(deviceType, deviceNumber, out var provider, out var simulation, out var error))
                    return BadRequest(error);

                return Ok(operation(provider!, simulation!));
            }
            catch (Exception ex)
            {
                return Ok(Failure(clientId, clientTransactionId, ex.Message));
            }
        }

        private static bool TryResolve(
            string deviceType,
            uint deviceNumber,
            out ISettingsProvider? provider,
            out ISimulation? simulation,
            out string error)
        {
            object? device = deviceType?.ToLowerInvariant() switch
            {
                "camera" => DeviceManager.Cameras.TryGetValue((int)deviceNumber, out var camera) ? camera : null,
                "covercalibrator" => DeviceManager.CoverCalibrators.TryGetValue((int)deviceNumber, out var cover) ? cover : null,
                "dome" => DeviceManager.Domes.TryGetValue((int)deviceNumber, out var dome) ? dome : null,
                "filterwheel" => DeviceManager.FilterWheels.TryGetValue((int)deviceNumber, out var filterWheel) ? filterWheel : null,
                "focuser" => DeviceManager.Focusers.TryGetValue((int)deviceNumber, out var focuser) ? focuser : null,
                "observingconditions" => DeviceManager.ObservingConditions.TryGetValue((int)deviceNumber, out var observing) ? observing : null,
                "rotator" => DeviceManager.Rotators.TryGetValue((int)deviceNumber, out var rotator) ? rotator : null,
                "safetymonitor" => DeviceManager.SafetyMonitors.TryGetValue((int)deviceNumber, out var safety) ? safety : null,
                "switch" => DeviceManager.Switches.TryGetValue((int)deviceNumber, out var switchDevice) ? switchDevice : null,
                "telescope" => DeviceManager.Telescopes.TryGetValue((int)deviceNumber, out var telescope) ? telescope : null,
                _ => null
            };

            provider = device as ISettingsProvider;
            simulation = device as ISimulation;
            if (device == null)
            {
                error = $"Device type '{deviceType}' instance {deviceNumber} does not exist.";
                return false;
            }
            if (provider == null || simulation == null)
            {
                error = $"Device type '{deviceType}' instance {deviceNumber} does not support the settings provider.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        private SettingsResponse Success(uint clientId, uint clientTransactionId, object value)
        {
            return new SettingsResponse
            {
                ClientTransactionID = clientTransactionId,
                ServerTransactionID = DeviceManager.ServerTransactionID,
                ErrorNumber = 0,
                ErrorMessage = string.Empty,
                Value = value
            };
        }

        private SettingsResponse Failure(uint clientId, uint clientTransactionId, string error)
        {
            return new SettingsResponse
            {
                ClientTransactionID = clientTransactionId,
                ServerTransactionID = DeviceManager.ServerTransactionID,
                ErrorNumber = 0x500,
                ErrorMessage = error,
                Value = null
            };
        }

        public sealed class SettingUpdate
        {
            public JsonElement? Value { get; set; }
        }

        public sealed class SettingDto
        {
            public string Key { get; init; } = string.Empty;
            public string Description { get; init; } = string.Empty;
            public string Type { get; init; } = string.Empty;
            public object? Value { get; init; }
            public object? Default { get; init; }
            public IReadOnlyCollection<string> Aliases { get; init; } = Array.Empty<string>();

            public static SettingDto FromSetting(ISetting setting)
            {
                return new SettingDto
                {
                    Key = setting.Key,
                    Description = setting.Description,
                    Type = setting.ValueType.Name,
                    Value = setting.ValueObject,
                    Default = setting.DefaultValueObject,
                    Aliases = setting.Aliases
                };
            }
        }

        public sealed class SettingsResponse
        {
            public uint ClientTransactionID { get; init; }
            public uint ServerTransactionID { get; init; }
            public int ErrorNumber { get; init; }
            public string ErrorMessage { get; init; } = string.Empty;
            public object? Value { get; init; }
        }
    }
}
