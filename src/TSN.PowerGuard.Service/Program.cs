using System;
using System.ServiceProcess;

namespace TSN.PowerGuard.Service
{
    internal static class Program
    {
        private const string _consoleArgument = "--console";



        private static void RunInConsole()
        {
            using (var host = new ServiceHost())
            {
                host.Start();
                Console.ReadLine();
            }
        }
        private static void RunAsService()
        {
            using (var service = new PowerGuardService())
                ServiceBase.Run(service);
        }
        private static void Main(string[] args)
        {
            if (args.Length == 1 && string.Equals(args[0], _consoleArgument, StringComparison.OrdinalIgnoreCase))
                RunInConsole();
            else
                RunAsService();
        }
    }
}