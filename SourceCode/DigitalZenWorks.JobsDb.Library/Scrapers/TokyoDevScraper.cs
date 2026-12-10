/////////////////////////////////////////////////////////////////////////////
// <copyright file="TokyoDevScraper.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Scrapers;

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;
using DigitalZenWorks.JobsDb.Library.Utilities;
using HtmlAgilityPack;
using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;

/// <summary>
/// Retrieves and saves TokyoDev listings from either page transport.
/// </summary>
internal sealed class TokyoDevScraper : JobScraperBase
{
	private static readonly Uri JobsPage =
		new Uri("https://www.tokyodev.com/jobs");

	private static readonly HttpClient HttpClient = new HttpClient();
	private readonly bool useBrowser;

	/// <summary>
	/// Initializes a new instance of the <see cref="TokyoDevScraper"/> class.
	/// </summary>
	/// <param name="jobRepository">Repository for stored jobs.</param>
	/// <param name="credentialRepository">Repository for credentials.</param>
	/// <param name="useBrowser">Whether to read pages through Chrome.</param>
	internal TokyoDevScraper(
		IJobRepository jobRepository,
		ICredentialRepository credentialRepository,
		bool useBrowser = false)
		: base(jobRepository, credentialRepository, "TokyoDev")
	{
		this.useBrowser = useBrowser;
	}

	/// <inheritdoc/>
	public override async Task<ScraperResult> ScrapeJobsAsync(
		SearchFilter? filter = null)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		ScraperResult result;
		try
		{
			if (useBrowser)
			{
				using IWebDriver browser = new ChromeDriver();
				browser.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(30);
				result = await ScrapePagesAsync(
					address => ReadBrowserPageAsync(browser, address))
					.ConfigureAwait(false);
			}
			else
			{
				result = await ScrapePagesAsync(HttpClient.GetStringAsync)
					.ConfigureAwait(false);
			}
		}
		catch (Exception exception) when
			(exception is HttpRequestException or
				IOException or
				TaskCanceledException or
				WebDriverException)
		{
			result = new ScraperResult();
			result.ErrorMessage = exception.Message;
		}

		result.Duration = stopwatch.Elapsed;
		return result;
	}

	/// <summary>
	/// Reads listings and details using the supplied page reader.
	/// </summary>
	/// <param name="readPage">Reads HTML from a TokyoDev page.</param>
	/// <returns>The outcome and any per-posting errors.</returns>
	internal async Task<ScraperResult> ScrapePagesAsync(
		Func<Uri, Task<string>> readPage)
	{
		string listingHtml = await readPage(JobsPage).ConfigureAwait(false);
		HtmlDocument document = ReadHtml(listingHtml);
		ScraperResult result = new ScraperResult();
		HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (HtmlNode anchor in document.DocumentNode.Descendants("a"))
		{
			Uri? posting = TokyoDevPostingLinks.FindPosting(anchor);
			if (posting == null || !seen.Add(posting.AbsolutePath))
			{
				continue;
			}

			result.JobsFound++;
			await ImportPostingAsync(anchor, posting, readPage, result)
				.ConfigureAwait(false);
		}

		if (result.Jobs.Count == 0)
		{
			result.ErrorMessage = "No TokyoDev postings could be saved.";
		}
		else
		{
			result.Success = true;
		}

		return result;
	}

	/// <inheritdoc/>
	protected override Task<bool> LoginAsync(ScraperCredential credential)
	{
		return Task.FromResult(true);
	}

	private static void ApplyRefresh(Job existing, Job job)
	{
		if (!string.IsNullOrEmpty(job.Title))
		{
			existing.Title = job.Title;
		}

		if (!string.IsNullOrEmpty(job.Company))
		{
			existing.Company = job.Company;
		}

		existing.Location = job.Location ?? existing.Location;
		existing.Description = job.Description ?? existing.Description;
		existing.Requirements = job.Requirements ?? existing.Requirements;
		existing.SalaryMin = job.SalaryMin ?? existing.SalaryMin;
		existing.SalaryMax = job.SalaryMax ?? existing.SalaryMax;
		existing.SalaryCurrency = job.SalaryCurrency ?? existing.SalaryCurrency;
		existing.JobType = job.JobType ?? existing.JobType;
		existing.RemoteType = job.RemoteType ?? existing.RemoteType;
		existing.DateScraped = DateTime.UtcNow;
	}

	private static async Task<string> ReadBrowserPageAsync(
		IWebDriver browser, Uri address)
	{
		await browser.Navigate().GoToUrlAsync(address).ConfigureAwait(false);
		return browser.PageSource;
	}

	private static HtmlDocument ReadHtml(string html)
	{
		HtmlDocument document = new HtmlDocument();
		document.LoadHtml(html);
		return document;
	}

	private static Job ReadListing(HtmlNode anchor, Uri posting)
	{
		HtmlNode? card = anchor.Ancestors("article").FirstOrDefault();
		HtmlNode? company = card?.SelectSingleNode(
			".//*[contains(@class, 'company')]");
		HtmlNode? location = card?.SelectSingleNode(
			".//*[contains(@class, 'location')]");
		Job job = new Job();
		job.Title = HtmlText.Normalize(anchor.InnerText);
		job.Company = HtmlText.Normalize(company?.InnerText);
		job.Location = ReadOptionalText(location);
		job.SourceUrl = posting.AbsoluteUri;
		job.SourceJobId = posting.AbsolutePath;
		job.DatePosted = DateTime.UtcNow;
		return job;
	}

	private static void ApplyDetails(
		Job job, HtmlDocument document, string postingPath)
	{
		HtmlNode root = document.DocumentNode;
		int postingSegment = postingPath.LastIndexOf(
			"/jobs/", StringComparison.Ordinal);
		string companyPath = postingPath.Substring(0, postingSegment);
		HtmlNode? company = root.Descendants("a").FirstOrDefault(link =>
			link.GetAttributeValue("href", string.Empty) == companyPath);
		string? companyName = ReadOptionalText(company);
		string? title = ReadOptionalText(root.SelectSingleNode("//h1"));
		if (companyName == null || title == null)
		{
			throw new InvalidDataException("Expected posting details are missing.");
		}

		job.Company = companyName;
		job.Title = title;
		job.Description = ReadOptionalText(root.SelectSingleNode(
			"//div[contains(@class, 'description') or " +
			"contains(@class, 'job-content')] | " +
			"//section[contains(@class, 'description') or " +
			"contains(@class, 'job-details')]"));
		job.Requirements = ReadOptionalText(root.SelectSingleNode(
			"//*[contains(@class, 'requirements')]"));
		job.JobType = ReadOptionalText(root.SelectSingleNode(
			"//span[contains(@class, 'job-type')]"));
		job.RemoteType = ReadOptionalText(root.SelectSingleNode(
			"//span[contains(@class, 'remote')]"));
		HtmlNode? salary = root.SelectSingleNode(
			"//*[contains(@class, 'salary')]");
		if (salary != null)
		{
			TokyoDevSalaryParser.Apply(
				salary.InnerText, job, defaultToUsd: false);
		}
	}

	private static string? ReadOptionalText(HtmlNode? node)
	{
		string text = HtmlText.Normalize(node?.InnerText);
		return text.Length == 0 ? null : text;
	}

	private async Task ImportPostingAsync(
		HtmlNode anchor,
		Uri posting,
		Func<Uri, Task<string>> readPage,
		ScraperResult result)
	{
		Job job = ReadListing(anchor, posting);
		job.Source = SourceName;
		try
		{
			string html = await readPage(posting).ConfigureAwait(false);
			HtmlDocument document = ReadHtml(html);
			ApplyDetails(job, document, posting.AbsolutePath);
		}
		catch (Exception exception) when
			(exception is HttpRequestException or
				InvalidDataException or
				IOException or
				TaskCanceledException or
				WebDriverException)
		{
			result.Errors.Add(
				$"{job.SourceJobId}: Unable to read details. " +
				exception.Message);
		}

		try
		{
			await SavePostingAsync(job, result).ConfigureAwait(false);
		}
		catch (Exception exception) when
			(exception is DbException or
				DbUpdateException)
		{
			result.Errors.Add(
				$"{job.SourceJobId}: Unable to save posting. " +
				exception.Message);
		}
	}

	private async Task SavePostingAsync(Job job, ScraperResult result)
	{
		if (string.IsNullOrWhiteSpace(job.SourceJobId))
		{
			throw new ArgumentException(
				"A source job ID is required.", nameof(job));
		}

		string sourceJobId = job.SourceJobId;
		Job? existing = await JobRepository.GetBySourceIdAsync(
			SourceName, sourceJobId).ConfigureAwait(false);

		if (existing == null)
		{
			if (string.IsNullOrEmpty(job.Title) ||
				string.IsNullOrEmpty(job.Company))
			{
				result.Errors.Add(
					$"{job.SourceJobId}: Missing title or company.");
				return;
			}

			job.DateScraped = DateTime.UtcNow;
			Job added = await JobRepository.AddAsync(job).ConfigureAwait(false);
			result.Jobs.Add(added);
			result.JobsAdded++;
			return;
		}

		ApplyRefresh(existing, job);
		Job updated = await JobRepository.UpdateAsync(existing)
			.ConfigureAwait(false);
		result.Jobs.Add(updated);
		result.JobsUpdated++;
	}
}
