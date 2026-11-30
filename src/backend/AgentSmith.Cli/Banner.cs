namespace AgentSmith.Cli;

internal static class Banner
{
    public static void Print()
    {
        var original = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(@"
  ██████╗ ██████╗ ██████╗ ███████╗ █████╗ ██████╗ ██╗     ██╗   ██╗
 ██╔════╝██╔═══██╗██╔══██╗██╔════╝██╔══██╗██╔══██╗██║     ╚██╗ ██╔╝
 ██║     ██║   ██║██║  ██║█████╗  ███████║██████╔╝██║      ╚████╔╝
 ██║     ██║   ██║██║  ██║██╔══╝  ██╔══██║██╔══██╗██║       ╚██╔╝
 ╚██████╗╚██████╔╝██████╔╝███████╗██║  ██║██████╔╝███████╗   ██║
  ╚═════╝ ╚═════╝ ╚═════╝ ╚══════╝╚═╝  ╚═╝╚═════╝ ╚══════╝   ╚═╝");
        Console.ForegroundColor = ConsoleColor.DarkGreen;
        Console.WriteLine("  Your AI. Your infrastructure. Your rules.\n");
        Console.WriteLine("  code · legal · security · workflows\n");
        Console.ForegroundColor = original;
    }
}
