namespace Common_glTF_Exporter
{
    using System;
    using System.Reflection;
    using Autodesk.Revit.DB;
    using Common_glTF_Exporter.Utils;

    public static class Settings
    {
        public static Preferences GetInfo() // SettingsConfig "leia.config" 파일을 Preferences 객체로 읽어옴 
        {
            Preferences preferences = new Preferences();
            PropertyInfo[] properties = typeof(Preferences).GetProperties();
            var preferenceType = typeof(Preferences);

            foreach (PropertyInfo property in properties)
            {
                string propertyName = property.Name;

                if (property.PropertyType == typeof(bool))
                {
                    var tempvalue = Convert.ToBoolean(SettingsConfig.GetValue(propertyName));
                    preferenceType.GetProperty(propertyName).SetValue(preferences, tempvalue);
                }

                if (property.PropertyType == typeof(CompressionEnum))
                {
                    string result = SettingsConfig.GetValue(propertyName).ToString();
                    Enum.TryParse(result, out CompressionEnum unitStatus);
                    preferenceType.GetProperty(propertyName).SetValue(preferences, unitStatus);
                }

                if (property.PropertyType == typeof(MaterialsEnum))
                {
                    string result = SettingsConfig.GetValue(propertyName).ToString();
                    Enum.TryParse(result, out MaterialsEnum unitStatus);
                    preferenceType.GetProperty(propertyName).SetValue(preferences, unitStatus);
                }

                if (property.PropertyType == typeof(FormatEnum))
                {
                    string result = SettingsConfig.GetValue(propertyName).ToString();
                    Enum.TryParse(result, out FormatEnum unitStatus);
                    preferenceType.GetProperty(propertyName).SetValue(preferences, unitStatus);
                }

                if (property.PropertyType == typeof(string))
                {
                    var tempvalue = SettingsConfig.GetValue(propertyName).ToString();
                    preferenceType.GetProperty(propertyName).SetValue(preferences, tempvalue);
                }

                if (property.PropertyType == typeof(ForgeTypeId))
                {
                    string result = SettingsConfig.GetValue(propertyName).ToString();
                    ForgeTypeId unitStatus = new ForgeTypeId(result);
                    preferenceType.GetProperty(propertyName).SetValue(preferences, unitStatus);
                }

                if (property.PropertyType == typeof(int))
                {
                    var tempvalue = Convert.ToInt32(SettingsConfig.GetValue(propertyName).ToString());
                    preferenceType.GetProperty(propertyName).SetValue(preferences, tempvalue);
                }
            }

            return preferences;
        }
    }
}
