/////////////////////////////////////////////////////////////////////////////
// <copyright file="Program.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbConsole;

using System;
using System.Globalization;
using System.Threading.Tasks;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;

/// <summary>
/// Runs the TokyoDev page inspection from the console.
/// </summary>
internal sealed class Program
{
	private static async Task Main(string[] args)
	{
		Console.WriteLine("Hello, World!");
		LoggerConfiguration loggingConfiguration = new LoggerConfiguration();
		LoggerSinkConfiguration sinks = loggingConfiguration.WriteTo;
		sinks.Console(
			outputTemplate: "{Message:lj}{NewLine}{Exception}",
			formatProvider: CultureInfo.InvariantCulture);
		using Logger logger = loggingConfiguration.CreateLogger();
		using ScraperTester tester = new ScraperTester(logger);

		// Analyze TokyoDev structure
		await tester.TestTokyoDev().ConfigureAwait(false);

		// Or test a specific selector
		// await tester.TestSelector(
		//     "https://www.tokyodev.com/jobs",
		//     "//div[contains(@class, 'job-card')]"
		// );
	}
}
