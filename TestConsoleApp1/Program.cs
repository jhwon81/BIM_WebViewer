using RED;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace TestConsoleApp1
{
    internal class Program
    {
        static void Main(string[] args)
        {
            string path = Assembly.GetAssembly(typeof(Program)).Location;
            string dir = Path.GetDirectoryName(path);
            Log.d("시작");
            Log.Start(dir);


            Log.d("종료");
            Log.Stop();
        }
    }
}
