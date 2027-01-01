using System;
using JinChuan;
internal static class LocalSmoke
{
    public static int Main(string[] args)
    {
        var hub = new Hub(args[0], System.IO.Path.Combine(args[0], ".test-settings"));
        try
        {
            hub.Start();
            Console.WriteLine(hub.Home);
            Console.Out.Flush();
            Console.ReadLine();
        }
        finally
        {
            hub.Shutdown();
        }
        return 0;
    }
}
