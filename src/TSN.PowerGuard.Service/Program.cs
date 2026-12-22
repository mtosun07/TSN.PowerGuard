using System;
using System.Linq;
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
                host.Start(false);
                Console.WriteLine("TSN PowerGuard service is running in console mode (pipe: " + AppPaths.PipeName + "). Press Enter to stop.");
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
            AppPaths.ConfigureFromArguments(args);
            if (args.Any(x => string.Equals(x, _consoleArgument, StringComparison.OrdinalIgnoreCase)))
                RunInConsole();
            else
                RunAsService();
        }
    }
}