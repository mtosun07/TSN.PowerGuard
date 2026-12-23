using System;
using System.Linq;
using System.ServiceProcess;

namespace TSN.PowerGuard.Service
{
    internal static class Program
    {
        private const string _consoleArgument = "--console";
        private const string _restoreNetworkArgument = "--restore-network";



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
            if (args.Contains(_restoreNetworkArgument, StringComparer.OrdinalIgnoreCase))
                ServiceHost.RestoreNetwork();
            else if (args.Contains(_consoleArgument, StringComparer.OrdinalIgnoreCase))
                RunInConsole();
            else
                RunAsService();
        }
    }
}