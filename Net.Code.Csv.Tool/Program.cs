using System.Text;
using Net.Code.Csv.Tool.Cli;

// Output for scripts and agents is UTF-8 when it is redirected, whatever the console code page.
if (Console.IsOutputRedirected) Console.OutputEncoding = new UTF8Encoding(false);

return NetcsvCommandLine.Run(args, Console.Out, Console.Error);
