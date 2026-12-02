using System.CommandLine.Parsing;
using AgentSmith.Cli;
using AgentSmith.Cli.Commands;

Banner.Print();
if (AgentSmith.Contracts.Naming.ProductVariables.Warning() is { } renamed) Console.Error.WriteLine(renamed); // 2026-12-02-ab71c

return await CliRootCommand.BuildParser().InvokeAsync(args);
