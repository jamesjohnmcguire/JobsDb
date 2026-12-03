/////////////////////////////////////////////////////////////////////////////
// <copyright file="ScraperTester.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbConsole;

using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using HtmlAgilityPack;
using Serilog;

/// <summary>
/// Utility class to help debug and test scrapers by analyzing HTML structure
/// Run this first to understand the page structure before adjusting selectors.
/// </summary>
internal sealed class ScraperTester : IDisposable
{
	private readonly HttpClient httpClient;
	private readonly ILogger logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScraperTester"/> class.
	/// </summary>
	/// <param name="logger">The logger for the diagnostic report.</param>
	public ScraperTester(ILogger logger)
	{
		this.logger = logger;
		httpClient = new HttpClient();
		httpClient.DefaultRequestHeaders.Add(
			"User-Agent",
			"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");
	}

	/// <summary>
	/// Fetches a page and saves it locally for inspection
	/// Also prints out potential selectors to use.
	/// </summary>
	/// <param name="address">The page address to inspect.</param>
	/// <param name="outputFile">The path where the page HTML is saved.</param>
	/// <returns>A task that completes after the page is inspected.</returns>
	public async Task AnalyzePageStructure(
		Uri address, string outputFile = "page_analysis.html")
	{
		logger.Information("Fetching {Address}", address);

		var html = await httpClient.GetStringAsync(address)
			.ConfigureAwait(false);

		// Save HTML for manual inspection
		await File.WriteAllTextAsync(outputFile, html).ConfigureAwait(false);
		logger.Information("Saved HTML to {OutputFile}", outputFile);
		logger.Information("Open the saved HTML in a text editor");

		// Parse and analyze
		HtmlDocument doc = new HtmlDocument();
		doc.LoadHtml(html);

		logger.Information("=== STRUCTURE ANALYSIS ===");

		// Look for common job listing patterns
		AnalyzeJobListings(doc);

		// Look for pagination
		AnalyzePagination(doc);

		// Look for job details
		AnalyzeJobDetails(doc);

		logger.Information("=== RECOMMENDATIONS ===");
		logger.Information("1. Search the saved HTML for job-related classes");
		logger.Information("2. Look for markup repeated across listings");
		logger.Information("3. Update the scraper selectors");
		logger.Information("4. Test the selectors with a small sample");
	}

	/// <summary>
	/// Releases the HTTP client owned by this instance.
	/// </summary>
	public void Dispose()
	{
		httpClient.Dispose();
	}

	/// <summary>
	/// Test a specific XPath selector and show what it returns.
	/// </summary>
	/// <param name="address">The page address to inspect.</param>
	/// <param name="xpath">
	/// The XPath expression to evaluate against the page.
	/// </param>
	/// <param name="maxResults">The maximum number of matches to print.</param>
	/// <returns>
	/// A task that completes after the matching nodes are reported.
	/// </returns>
	public async Task TestSelector(
		Uri address, string xpath, int maxResults = 5)
	{
		var html = await httpClient.GetStringAsync(address)
			.ConfigureAwait(false);
		HtmlDocument doc = new HtmlDocument();
		doc.LoadHtml(html);

		HtmlNodeCollection? nodes = doc.DocumentNode.SelectNodes(xpath);

		if (nodes == null || nodes.Count == 0)
		{
			logger.Warning("No nodes found for {XPath}", xpath);
			return;
		}

		logger.Information(
			"Found {NodeCount} nodes for {XPath}",
			nodes.Count,
			xpath);

		var count = 0;
		foreach (HtmlNode? node in nodes.Take(maxResults))
		{
			count++;
			logger.Information("--- Result {ResultNumber} ---", count);
			logger.Information("Tag: {TagName}", node.Name);
			string text = node.InnerText;
			text = text.Trim();
			int previewLength = Math.Min(100, text.Length);
			string preview = text.Substring(0, previewLength);
			logger.Information("Text: {Text}", preview);

			if (node.Attributes.Count > 0)
			{
				logger.Information("Attributes:");
				foreach (HtmlAttribute? attr in node.Attributes.Take(5))
				{
					logger.Information(
						"  {AttributeName} = {AttributeValue}",
						attr.Name,
						attr.Value);
				}
			}
		}
	}

	/// <summary>
	/// Quick test specifically for TokyoDev.
	/// </summary>
	/// <returns>
	/// A task that completes after the TokyoDev page is inspected.
	/// </returns>
	public async Task TestTokyoDev()
	{
		logger.Information("=== TOKYODEV STRUCTURE TEST ===");

		Uri address = new Uri("https://www.tokyodev.com/jobs");
		await AnalyzePageStructure(address, "tokyodev_jobs.html")
			.ConfigureAwait(false);

		logger.Information("=== NEXT STEPS ===");
		logger.Information("1. Open tokyodev_jobs.html in your browser");
		logger.Information("2. Open DevTools (F12) and inspect job listings");
		logger.Information("3. Find the markup that wraps each job");
		logger.Information("4. Update the selectors in TokyoDevScraper.cs");
		logger.Information("5. Run this test again to verify");
	}

	private void AnalyzeJobListings(HtmlDocument doc)
	{
		logger.Information("--- Job Listing Candidates ---");

		// Check for common patterns
		(string, string)[] patterns = new[]
		{
			("//div[contains(@class, 'job')]", "Divs with 'job' in class"),
			("//article", "Article elements"),
			("//li[contains(@class, 'listing')]", "List items with 'listing'"),
			("//a[contains(@href, '/jobs/')]", "Links to job pages"),
			("//div[contains(@class, 'card')]", "Divs with 'card' in class"),
			("//div[@data-job-id]", "Divs with job-id data attribute")
		};

		foreach ((string? xpath, string? description) in patterns)
		{
			HtmlNodeCollection? nodes = doc.DocumentNode.SelectNodes(xpath);
			if (nodes != null && nodes.Count > 0)
			{
				logger.Information(
					"Found {NodeCount} nodes: {Description}",
					nodes.Count,
					description);
				logger.Information("  XPath: {XPath}", xpath);

				// Show a sample
				if (nodes.Count > 0)
				{
					var sample = nodes[0].OuterHtml;
					if (sample.Length > 300)
					{
						sample = string.Concat(sample.AsSpan(0, 300), "...");
					}

					logger.Information("  Sample: {Sample}", sample);
				}
			}
		}
	}

	private void AnalyzePagination(HtmlDocument doc)
	{
		logger.Information("--- Pagination Detection ---");

		var paginationPatterns = new[]
		{
			"//nav[contains(@class, 'pagination')]",
			"//div[contains(@class, 'pagination')]",
			"//a[contains(text(), 'Next')]",
			"//button[contains(text(), 'Load more')]"
		};

		foreach (var xpath in paginationPatterns)
		{
			HtmlNodeCollection? nodes = doc.DocumentNode.SelectNodes(xpath);
			if (nodes != null && nodes.Count > 0)
			{
				logger.Information("Found pagination: {XPath}", xpath);
				logger.Information("  Count: {NodeCount}", nodes.Count);
			}
		}
	}

	private void AnalyzeJobDetails(HtmlDocument doc)
	{
		logger.Information("--- Job Detail Elements ---");

		(string, string)[] detailPatterns = new[]
		{
			("//h1", "Main headings (likely job titles)"),
			("//h2", "Secondary headings"),
			("//h3", "Tertiary headings"),
			("//div[contains(@class, 'description')]", "Description containers"),
			("//div[contains(@class, 'salary')]", "Salary information"),
			("//span[contains(@class, 'location')]", "Location tags"),
			("//div[contains(@class, 'company')]", "Company information")
		};

		foreach ((string? xpath, string? description) in detailPatterns)
		{
			HtmlNodeCollection? nodes = doc.DocumentNode.SelectNodes(xpath);
			if (nodes != null)
			{
				logger.Information(
					"  {NodeCount} x {Description}",
					nodes.Count,
					description);
			}
		}
	}
}
