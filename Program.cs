using System.Diagnostics.CodeAnalysis;
using Spectre.Console.Cli;

namespace NiTiSon.VidOptimizer;

internal static class Program
{
	[UnconditionalSuppressMessage("AOT", "IL3050:Calling members annotated with 'RequiresDynamicCodeAttribute' may break functionality when AOT compiling.",
		Justification = "<Pending>")]
	private static int Main(string[] args)
	{
		CommandApp<DefaultCommand> app = new();
		app.Configure(config =>
		{
			//config.AddExample("World", "-c", "2");
		});
		return app.Run(args);
	}
}