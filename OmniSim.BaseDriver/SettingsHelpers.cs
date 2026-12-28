using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace OmniSim.BaseDriver
{
    public static class SettingsHelpers
    {
        public static System.Collections.Generic.IEnumerable<PropertyInfo> GetSettingsProperties(Type DriverType)
        {
            var types = DriverType.GetProperties();
            var props = types.Where(p =>
                p.PropertyType.IsGenericType &&
                p.PropertyType.GetGenericTypeDefinition() == typeof(Setting<>));
            return props;
        }

        public static void RegisterSettings(SettingRegistry registry, object owner)
        {
            ArgumentNullException.ThrowIfNull(registry);
            ArgumentNullException.ThrowIfNull(owner);

            foreach (var property in GetSettingsProperties(owner.GetType()))
            {
                if (property.GetValue(owner) is ISetting setting)
                    registry.Register(setting);
            }
        }
    }
}
