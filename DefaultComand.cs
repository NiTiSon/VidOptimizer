using System.ComponentModel;
using FFMpegCore;
using FFMpegCore.Enums;
using Microsoft.Extensions.FileSystemGlobbing;
using Spectre.Console;
using Spectre.Console.Cli;

namespace NiTiSon.VidOptimizer;

internal class DefaultCommand : Command<DefaultCommand.Settings>
{
	public sealed class Settings : CommandSettings
	{
		[CommandArgument(0, "[path]")]
		public string? Directory { get; init; } = null;

		[CommandOption("--glob")]
		[Description("Glob pattern for targeting video files")]
		[DefaultValue("**.mp4")]
		public string GlobPattern { get; init; } = null!;
	}

	public override int Execute(CommandContext context, Settings settings, CancellationToken cancellation)
	{
		Matcher matcher = new();
		matcher.AddInclude(settings.GlobPattern);

		string[] files = [.. matcher.GetResultsInFullPath(settings.Directory ?? Directory.GetCurrentDirectory())];
		if (files.Length == 0)
		{
			AnsiConsole.MarkupLine($"[red]Not found any files, that satisfy the pattern '{settings.GlobPattern.EscapeMarkup()}'.[/]");
			return -1;
		}

		AnsiConsole.MarkupLine($"[green]Found {files.Length} files.[/]");

		var fileGroups = files.Select(t => new FileInfo(t)).GroupBy(f => f.Directory, DirectoryPathComparer.Instance);

		AnsiConsole.Progress()
			.AutoClear(true)
			.Columns(
				new SpinnerColumn(),
				new TaskDescriptionColumn(),
				new ProgressBarColumn(),
				new PercentageColumn(),
				new ElapsedTimeColumn())
			.Start(ctx =>
			{
				DirectoryInfo tmpDirectory = Directory.CreateTempSubdirectory();

				foreach (var group in fileGroups)
				{
					int groupCount = group.Count();
					int processed = 0;
					ProgressTask groupTask = ctx.AddTask((group.Key!.Name + Path.DirectorySeparatorChar).EscapeMarkup(), autoStart: true, maxValue: groupCount * 100);

					foreach (FileInfo info in group)
					{
						IMediaAnalysis mediaInfo = FFProbe.Analyse(info.FullName);
						ProgressTask fileTask = ctx.AddTask(info.Name.EscapeMarkup(), autoStart: true);

						string format = Path.GetExtension(info.Name);
						string tmpFile = Path.Combine(tmpDirectory.FullName, Guid.NewGuid().ToString("D") + format);

						FFMpegArguments
							.FromFileInput(info)
							.OutputToFile(tmpFile, overwrite: true, options => {
								options.WithVideoCodec(VideoCodec.LibX265);
								options.WithConstantRateFactor(20);
								options.WithFastStart();
								options.WithAudioCodec(AudioCodec.Copy);
							})
							.NotifyOnPercentageProgress(percent =>
							{
								fileTask.Value = percent;
								groupTask.Value = (100 * processed) + percent;
							}, mediaInfo.Duration)
							.ProcessSynchronously(cancellationToken: cancellation);

						fileTask.StopTask();
						processed++;

						File.Move(tmpFile, info.FullName, overwrite: true);
						File.Delete(tmpFile);
					}
					groupTask.StopTask();
				}

				tmpDirectory.Delete();
			});
		return 0;
	}

	private sealed class DirectoryPathComparer : IEqualityComparer<DirectoryInfo?>
	{
		public static readonly DirectoryPathComparer Instance = new();

		private DirectoryPathComparer()
		{ }

		public bool Equals(DirectoryInfo? x, DirectoryInfo? y)
		{
			if (ReferenceEquals(x, y)) return true;
			if (x is null) return false;
			if (y is null) return false;
			if (x.GetType() != y.GetType()) return false;
			return x.FullName == y.FullName;
		}

		public int GetHashCode(DirectoryInfo obj)
		{
			return obj.FullName.GetHashCode();
		}
	}
}