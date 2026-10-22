using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using static System.Net.WebRequestMethods;

namespace Common_glTF_Exporter
{
    public class Links
    {
        public static string leiaWebsite = "https://e-verse.com/leia-plugin/";
        public static string configDir =  Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Leia");
    }
}
