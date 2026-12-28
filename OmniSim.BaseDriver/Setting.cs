#nullable enable
using ASCOM.Common.Interfaces;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace OmniSim.BaseDriver
{
    public interface ISetting
    {
        string Key { get; }
        string Description { get; }
        Type ValueType { get; }
        object? DefaultValueObject { get; }
        object? ValueObject { get; }
        IReadOnlyCollection<string> Aliases { get; }
        void Reset();
        bool TrySet(object? value, out string? error);
        bool TryLoad(IProfile profile, out string? error);
        bool TrySave(IProfile profile, out string? error);
    }

    public interface ISettingsProvider
    {
        IReadOnlyCollection<ISetting> SettingsMetadata { get; }
        ISetting? FindSetting(string key);
        bool TrySetSetting(string key, object? value, out ISetting? setting, out string? error);
        bool SaveSettingsToProfile(out IReadOnlyCollection<string> errors);
        void ResetSettingsToDefaults();
    }

    public sealed class SettingRegistry
    {
        private readonly Dictionary<string, ISetting> settings = new(StringComparer.Ordinal);

        public IReadOnlyCollection<ISetting> Settings => settings.Values.ToArray();

        public void Register(ISetting setting)
        {
            ArgumentNullException.ThrowIfNull(setting);

            if (string.IsNullOrWhiteSpace(setting.Key))
                throw new ArgumentException("A setting key is required.", nameof(setting));

            if (settings.ContainsKey(setting.Key))
                throw new InvalidOperationException($"A setting with key '{setting.Key}' is already registered.");

            settings.Add(setting.Key, setting);
        }

        public void Register(params ISetting[] settingsToRegister)
        {
            foreach (var setting in settingsToRegister)
                Register(setting);
        }

        public bool TryLoad(IProfile profile, out IReadOnlyCollection<string> errors)
        {
            var failures = new List<string>();
            foreach (var setting in settings.Values)
            {
                if (!setting.TryLoad(profile, out var error))
                    failures.Add(error ?? $"Failed to load setting '{setting.Key}'.");
            }

            errors = failures;
            return failures.Count == 0;
        }

        public bool TrySave(IProfile profile, out IReadOnlyCollection<string> errors)
        {
            var failures = new List<string>();
            foreach (var setting in settings.Values)
            {
                if (!setting.TrySave(profile, out var error))
                    failures.Add(error ?? $"Failed to save setting '{setting.Key}'.");
            }

            errors = failures;
            return failures.Count == 0;
        }

        public void Reset()
        {
            foreach (var setting in settings.Values)
                setting.Reset();
        }

        public void Reset(IProfile profile)
        {
            Reset();
            foreach (var setting in settings.Values)
                setting.TrySave(profile, out _);
        }

        public ISetting? Find(string key)
        {
            return settings.Values.FirstOrDefault(setting =>
                string.Equals(setting.Key, key, StringComparison.OrdinalIgnoreCase));
        }

        public bool TrySet(IReadOnlyDictionary<string, object?> values, out IReadOnlyCollection<string> errors)
        {
            var failures = new List<string>();
            foreach (var pair in values)
            {
                var setting = Find(pair.Key);
                if (setting == null)
                {
                    failures.Add($"Unknown setting '{pair.Key}'.");
                    continue;
                }

                if (!setting.TrySet(pair.Value, out var error))
                    failures.Add(error ?? $"Failed to set setting '{pair.Key}'.");
            }

            errors = failures;
            return failures.Count == 0;
        }
    }

    public class Setting<T>(string key, string description) : ISetting
    {
        private T value = default!;
        private Func<T, string?>? validator;

        public T Value
        {
            get => value;
            set
            {
                var error = validator?.Invoke(value);
                if (error != null)
                    throw new ArgumentException(error, nameof(value));
                this.value = value;
            }
        }

        public T DefaultValue { get; set; } = default!;
        public IReadOnlyList<string> AliasKeys { get; } = new List<string>();
        public IReadOnlyCollection<string> Aliases => AliasKeys;
        public Type ValueType => typeof(T);
        public object? DefaultValueObject => DefaultValue;
        public object? ValueObject => Value;

        public string Description
        {
            get; set;
        } = description;

        public string Key
        {
            get; set;
        } = key;

        public Setting(string key, string description, T default_value) : this(key, description)
        {
            DefaultValue = default_value;
            Value = default_value;
        }

        public Setting<T> WithAlias(params string[] aliases)
        {
            foreach (var alias in aliases)
            {
                if (!string.IsNullOrWhiteSpace(alias) &&
                    !AliasKeys.Contains(alias, StringComparer.Ordinal))
                    ((List<string>)AliasKeys).Add(alias);
            }
            return this;
        }

        public Setting<T> WithValidator(Func<T, string?> validation)
        {
            validator = validation;
            return this;
        }

        public Setting<T> WithRange(T minimum, T maximum)
        {
            validator = valueToValidate =>
            {
                if (valueToValidate is IComparable comparable &&
                    minimum is IComparable comparableMinimum &&
                    maximum is IComparable comparableMaximum)
                {
                    if (comparable.CompareTo(comparableMinimum) < 0 ||
                        comparable.CompareTo(comparableMaximum) > 0)
                        return $"Value must be between {minimum} and {maximum}.";
                }
                return null;
            };
            return this;
        }

        public void Reset()
        {
            value = DefaultValue;
        }

        public bool TrySet(object? value, out string? error)
        {
            if (value == null)
            {
                error = $"Setting '{Key}' cannot be null.";
                return false;
            }

            try
            {
                string serialized;
                if (value is System.Text.Json.JsonElement element)
                {
                    serialized = element.ValueKind == System.Text.Json.JsonValueKind.String
                        ? element.GetString() ?? string.Empty
                        : element.GetRawText();
                }
                else
                {
                    serialized = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                }

                if (!SettingsExtensions.TryConvert(serialized, out T converted))
                {
                    error = $"Setting '{Key}' has invalid value '{serialized}'.";
                    return false;
                }

                var validationError = validator?.Invoke(converted);
                if (validationError != null)
                {
                    error = $"Setting '{Key}' failed validation: {validationError}";
                    return false;
                }

                this.value = converted;
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed to set setting '{Key}': {ex.Message}";
                return false;
            }
        }

        public bool TryLoad(IProfile profile, out string? error)
        {
            try
            {
                var serialized = profile.ContainsKey(Key)
                    ? profile.GetValue(Key)
                    : null;

                if (serialized == null)
                {
                    foreach (var alias in AliasKeys)
                    {
                        if (profile.ContainsKey(alias))
                        {
                            serialized = profile.GetValue(alias);
                            profile.WriteValue(Key, serialized);
                            break;
                        }
                    }
                }

                if (serialized == null)
                {
                    Reset();
                    error = null;
                    return true;
                }

                if (!SettingsExtensions.TryConvert(serialized, out T converted))
                {
                    error = $"Setting '{Key}' has invalid value '{serialized}'.";
                    return false;
                }

                var validationError = validator?.Invoke(converted);
                if (validationError != null)
                {
                    error = $"Setting '{Key}' failed validation: {validationError}";
                    return false;
                }

                value = converted;
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed to load setting '{Key}': {ex.Message}";
                return false;
            }
        }

        public bool TrySave(IProfile profile, out string? error)
        {
            try
            {
                var validationError = validator?.Invoke(value);
                if (validationError != null)
                {
                    error = $"Setting '{Key}' failed validation: {validationError}";
                    return false;
                }

                profile.WriteValue(Key, SettingsExtensions.CultureSafeString(value));
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = $"Failed to save setting '{Key}': {ex.Message}";
                return false;
            }
        }

        public override string ToString()
        {
            return SettingsExtensions.CultureSafeString(this.Value);
        }

    }

    public static class SettingsExtensions
    {
        internal static bool TryConvert<T>(string serialized, out T value)
        {
            try
            {
                var targetType = typeof(T);
                object? converted;

                if (targetType.IsEnum)
                {
                    converted = Enum.Parse(targetType, serialized, true);
                }
                else if (targetType == typeof(string))
                {
                    converted = serialized;
                }
                else if (targetType == typeof(bool))
                {
                    converted = bool.Parse(serialized);
                }
                else if (targetType == typeof(DateTime))
                {
                    converted = DateTime.Parse(serialized, CultureInfo.InvariantCulture);
                }
                else
                {
                    converted = Convert.ChangeType(serialized, targetType, CultureInfo.InvariantCulture);
                }

                value = (T)converted!;
                return true;
            }
            catch
            {
                value = default!;
                return false;
            }
        }

        public static void SetSetting<T>(this ASCOM.Common.Interfaces.IProfile Profile, Setting<T> Setting)  
        {
            Profile.WriteValue(Setting.Key, CultureSafeString(Setting.Value));
        }

        public static void SetSettingDefault<T>(this ASCOM.Common.Interfaces.IProfile Profile, Setting<T> Setting)
        {
            Profile.WriteValue(Setting.Key, CultureSafeString(Setting.DefaultValue));
        }

        internal static string CultureSafeString<T>(T value)
        {
            if (value is float)
            {
                return Convert.ToSingle(value).ToString(CultureInfo.InvariantCulture);
            }
            else if (value is double)
            {
                return Convert.ToDouble(value).ToString(CultureInfo.InvariantCulture);
            }
            else if (value is bool)
            {
                return Convert.ToBoolean(value).ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                return value?.ToString() ?? string.Empty;
            }
        }

        public static string GetSettingReturningDefault(this ASCOM.Common.Interfaces.IProfile Profile, Setting<string> Setting)
        {
            return Profile.GetValue(Setting.Key, Setting.DefaultValue.ToString());
        }

        public static float GetSettingReturningDefault(this ASCOM.Common.Interfaces.IProfile Profile, Setting<float> Setting)
        {
            return Convert.ToSingle(Profile.GetValue(Setting.Key, Setting.DefaultValue.ToString()), CultureInfo.InvariantCulture);
        }

        public static double GetSettingReturningDefault(this ASCOM.Common.Interfaces.IProfile Profile, Setting<double> Setting)
        {
            return Convert.ToDouble(Profile.GetValue(Setting.Key, Setting.DefaultValue.ToString()), CultureInfo.InvariantCulture);
        }

        public static bool GetSettingReturningDefault(this ASCOM.Common.Interfaces.IProfile Profile, Setting<bool> Setting)
        {
            return Convert.ToBoolean(Profile.GetValue(Setting.Key, Setting.DefaultValue.ToString()), CultureInfo.InvariantCulture);
        }

        public static int GetSettingReturningDefault(this ASCOM.Common.Interfaces.IProfile Profile, Setting<int> Setting)
        {
            return Convert.ToInt32(Profile.GetValue(Setting.Key, Setting.DefaultValue.ToString()), CultureInfo.InvariantCulture);
        }

        public static short GetSettingReturningDefault(this ASCOM.Common.Interfaces.IProfile Profile, Setting<short> Setting)
        {
            return Convert.ToInt16(Profile.GetValue(Setting.Key, Setting.DefaultValue.ToString()), CultureInfo.InvariantCulture);
        }
    }
}
