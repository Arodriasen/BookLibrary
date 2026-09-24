using System.Configuration;

namespace BookLibrary.Properties
{
    internal sealed class Settings : ApplicationSettingsBase
    {
        private static Settings _default = (Settings)Synchronized(new Settings());

        public static Settings Default => _default;

        [UserScopedSetting]
        [DefaultSettingValue("")]
        public string LastDatabasePath
        {
            get => (string)this[nameof(LastDatabasePath)];
            set => this[nameof(LastDatabasePath)] = value;
        }
    }
}
