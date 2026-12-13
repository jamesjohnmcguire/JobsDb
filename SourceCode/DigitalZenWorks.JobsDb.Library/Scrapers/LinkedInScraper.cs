/////////////////////////////////////////////////////////////////////////////
// <copyright file="LinkedInScraper.cs" company="Digital Zen Works">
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
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library;
using DigitalZenWorks.JobsDb.Library.Configuration;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;
using DigitalZenWorks.JobsDb.Library.Services;
using DigitalZenWorks.JobsDb.Library.Utilities;
using HtmlAgilityPack;
using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Serilog;

/// <summary>
/// LinkedIn scraper using Selenium WebDriver for browser automation
/// Handles login and job search scraping with anti-detection measures.
/// </summary>
public class LinkedInScraper : JobScraperBase
{
	private const string LinkedInJobsUrl = "https://www.linkedin.com/jobs/search/";
	private const string LinkedInLoginUrl = "https://www.linkedin.com/login";
	private const string LinkedInPageFileName = "linkedin.html";
	private const string MasterPassword = "JobsDb2024!"; // Should match CredentialsWindow

	private readonly CookieManager cookieManager;
	private readonly ConfigurationManager configManager;
	private IWebDriver driver = null!;
	private bool isLoggedIn;

	/// <summary>
	/// Initializes a new instance of the <see cref="LinkedInScraper"/> class.
	/// </summary>
	/// <param name="jobRepository">The repository for stored listings.</param>
	/// <param name="credentialRepository">
	/// The repository for stored source credentials.
	/// </param>
	/// <param name="cookieManager">
	/// The cookie manager, or null to use the default.
	/// </param>
	/// <param name="configManager">
	/// The configuration manager, or null to use the default.
	/// </param>
	public LinkedInScraper(
		IJobRepository jobRepository,
		ICredentialRepository credentialRepository,
		CookieManager? cookieManager = null,
		ConfigurationManager? configManager = null)
		: base(jobRepository, credentialRepository, "LinkedIn")
	{
		this.cookieManager = cookieManager ?? new CookieManager();
		this.configManager = configManager ?? new ConfigurationManager();
	}

	/// <inheritdoc/>
	public override async Task<ScraperResult> ScrapeJobsAsync(
		SearchFilter? filter = null)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		ScraperResult result = new ScraperResult();

		try
		{
			using IWebDriver sessionDriver = CreateDriver();
			driver = sessionDriver;
			ConfigureDriver(sessionDriver);

			ScraperCredential? credential =
				await GetCredentialsAsync().ConfigureAwait(false);

			if (credential == null || !credential.IsActive)
			{
				result.Success = false;
				result.ErrorMessage = "LinkedIn credentials not configured or inactive";
				Log.Warning("{Failure}", result.ErrorMessage);
				return result;
			}

			// Login to LinkedIn
			Log.Debug("Signing in to LinkedIn");
			bool loginSuccess =
				await LoginAsync(credential).ConfigureAwait(false);

			if (!loginSuccess)
			{
				result.Success = false;
				result.ErrorMessage = "Failed to login to LinkedIn";
				Log.Warning("{Failure}", result.ErrorMessage);
				return result;
			}

			Log.Debug("Signed in to LinkedIn");

			// Build search URL with filters
			Uri searchAddress = BuildSearchAddress(filter);
			Log.Debug("Opening the LinkedIn job search");
			INavigation navigation = driver.Navigate();
			await navigation.GoToUrlAsync(searchAddress)
				.ConfigureAwait(false);

			// Wait for jobs to load
			await Task.Delay(4000).ConfigureAwait(false);

			// Scroll to load more jobs (LinkedIn uses lazy loading)
			Log.Debug("Scrolling to load more LinkedIn jobs");
			for (int i = 0; i < 3; i++)
			{
				((IJavaScriptExecutor)driver).ExecuteScript("window.scrollTo(0, document.body.scrollHeight);");
				await Task.Delay(2000).ConfigureAwait(false);
			}

			// Get page source and parse
			string pageSource = driver.PageSource;

			await File.WriteAllTextAsync(LinkedInPageFileName, pageSource)
				.ConfigureAwait(false);
			Log.Debug(
				"Saved LinkedIn HTML to {FileName}",
				LinkedInPageFileName);

			HtmlDocument doc = new HtmlDocument();
			doc.LoadHtml(pageSource);

			// Parse job cards - LinkedIn frequently changes class names
			List<HtmlNode>? jobCards = FindJobCards(doc);

			if (jobCards == null || jobCards.Count == 0)
			{
				Log.Warning(
					"No LinkedIn job cards found. Check {FileName}",
					LinkedInPageFileName);
				result.Success = false;
				result.ErrorMessage = "No job listings found on page";
				return result;
			}

			Log.Debug("Found {JobCount} LinkedIn job listings", jobCards.Count);

			foreach (HtmlNode card in jobCards)
			{
				try
				{
					Job? job = ParseJobCard(card);

					if (job != null && job.SourceJobId is string sourceJobId &&
						!string.IsNullOrEmpty(job.Title))
					{
						Log.Debug(
							"Processing LinkedIn job {JobIdentifier}",
							sourceJobId);

						await FetchJobDetailsAsync(job).ConfigureAwait(false);

						Job? existing = await JobRepository
							.GetBySourceIdAsync(
								SourceName, sourceJobId)
							.ConfigureAwait(false);

						if (existing == null)
						{
							await AddOrUpdateJobAsync(job).ConfigureAwait(false);
							result.JobsAdded++;
						}
						else
						{
							await AddOrUpdateJobAsync(job).ConfigureAwait(false);
							result.JobsUpdated++;
						}

						result.Jobs.Add(job);
					}
				}
				catch (Exception exception) when
					(exception is DbException or
						DbUpdateException)
				{
					Type exceptionClass = exception.GetType();
					string exceptionType = exceptionClass.Name;
					Log.Warning(
						"Could not save a LinkedIn job ({ErrorType})",
						exceptionType);
				}
			}

			result.JobsFound = result.Jobs.Count;
			result.Success = true;
			Log.Information(
				"LinkedIn scrape: {JobsAdded} added, {JobsUpdated} updated",
				result.JobsAdded,
				result.JobsUpdated);
		}
		catch (Exception exception) when
			(exception is DbException or
				IOException or
				UnauthorizedAccessException or
				WebDriverException)
		{
			result.Success = false;
			result.ErrorMessage = exception.Message;
			Type exceptionClass = exception.GetType();
			string exceptionType = exceptionClass.Name;
			Log.Error("LinkedIn scraping failed ({ErrorType})", exceptionType);
		}
		finally
		{
			driver = null!;
		}

		stopwatch.Stop();
		result.Duration = stopwatch.Elapsed;
		return result;
	}

	/// <inheritdoc/>
	protected override async Task<bool> LoginAsync(ScraperCredential credential)
	{
		ArgumentNullException.ThrowIfNull(credential);

		try
		{
			Uri loginAddress = new Uri(LinkedInLoginUrl, UriKind.Absolute);
			INavigation navigation = driver.Navigate();
			await navigation.GoToUrlAsync(loginAddress)
				.ConfigureAwait(false);
			await Task.Delay(2000).ConfigureAwait(false);

			// Find and fill username
			IWebElement usernameField = driver.FindElement(By.Id("username"));
			usernameField.Clear();

			// Type slowly to appear more human
			foreach (char c in credential.Username)
			{
				usernameField.SendKeys(c.ToString());
				await Task.Delay(100).ConfigureAwait(false);
			}

			// Find and fill password
			IWebElement passwordField = driver.FindElement(By.Id("password"));
			passwordField.Clear();

			string decryptedPassword = CredentialEncryption.Decrypt(
				credential.EncryptedPassword,
				MasterPassword);

			foreach (char c in decryptedPassword)
			{
				passwordField.SendKeys(c.ToString());
				await Task.Delay(100).ConfigureAwait(false);
			}

			// Click login button
			IWebElement loginButton =
				driver.FindElement(By.XPath("//button[@type='submit']"));
			loginButton.Click();

			// Wait for redirect
			await Task.Delay(5000).ConfigureAwait(false);

			// Check if we need to handle 2FA or verification
			if (driver.Url.Contains("checkpoint", StringComparison.InvariantCultureIgnoreCase) ||
				driver.Url.Contains("challenge", StringComparison.InvariantCultureIgnoreCase))
			{
				Log.Warning(
					"Complete LinkedIn verification within 60 seconds");
				await Task.Delay(60000).ConfigureAwait(false);
			}

			// Check if login was successful
			isLoggedIn = driver.Url.Contains("feed", StringComparison.InvariantCultureIgnoreCase) ||
							driver.Url.Contains("jobs", StringComparison.InvariantCultureIgnoreCase) ||
							driver.Url.Contains("mynetwork", StringComparison.InvariantCultureIgnoreCase) ||
							!driver.Url.Contains("login", StringComparison.InvariantCultureIgnoreCase);

			if (isLoggedIn)
			{
				Log.Debug("LinkedIn verified the sign-in");
				credential.LastUsed = DateTime.UtcNow;
				await CredentialRepository.AddOrUpdateAsync(credential)
					.ConfigureAwait(false);
			}
			else
			{
				Log.Warning("LinkedIn sign-in verification failed");
			}

			return isLoggedIn;
		}
		catch (Exception exception) when
			(exception is CryptographicException or
				DbException or
				DbUpdateException or
				FormatException or
				WebDriverException)
		{
			Type exceptionClass = exception.GetType();
			string exceptionType = exceptionClass.Name;
			Log.Error("LinkedIn sign-in failed ({ErrorType})", exceptionType);
			return false;
		}
	}

	private static Uri BuildSearchAddress(SearchFilter? filter)
	{
		List<string> parameters = new List<string>();

		if (filter != null)
		{
			if (!string.IsNullOrEmpty(filter.Keywords))
			{
				parameters.Add($"keywords={Uri.EscapeDataString(filter.Keywords)}");
			}

			if (!string.IsNullOrEmpty(filter.Location))
			{
				parameters.Add($"location={Uri.EscapeDataString(filter.Location)}");
			}
		}
		else
		{
			// Default search for Tokyo/Japan developer jobs
			parameters.Add("keywords=software%20developer");
			parameters.Add("location=Tokyo%2C%20Japan");
		}

		parameters.Add("f_TPR=r86400"); // Past 24 hours
		parameters.Add("f_JT=F"); // Full-time
		parameters.Add("sortBy=DD"); // Sort by date (most recent first)

		string query = string.Join("&", parameters);
		string searchUrl = LinkedInJobsUrl + "?" + query;
		return new Uri(searchUrl, UriKind.Absolute);
	}

	private static void ConfigureDriver(IWebDriver driver)
	{
		driver.Manage().Timeouts().ImplicitWait = TimeSpan.FromSeconds(10);
		driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(30);

		// Remove webdriver property
		IJavaScriptExecutor jsExecutor = (IJavaScriptExecutor)driver;
		jsExecutor.ExecuteScript("Object.defineProperty(navigator, 'webdriver', {get: () => undefined})");
	}

	private static IWebDriver CreateDriver()
	{
		ChromeOptions options = new ChromeOptions();

		// Anti-detection settings
		options.AddArgument("--disable-blink-features=AutomationControlled");
		options.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
		options.AddArgument("--disable-gpu");
		options.AddArgument("--no-sandbox");
		options.AddArgument("--disable-dev-shm-usage");
		options.AddArgument("--window-size=1920,1080");

		// Optional: Run headless (comment out to see the browser)
		// options.AddArgument("--headless=new");
		options.AddExcludedArgument("enable-automation");
		options.AddAdditionalOption("useAutomationExtension", false);

		return new ChromeDriver(options);
	}

	private static List<HtmlNode>? FindJobCards(HtmlDocument doc)
	{
		// Try multiple selector strategies (LinkedIn changes these frequently)
		Func<List<HtmlNode>?>[] strategies = new Func<List<HtmlNode>?>[]
		{
			() => doc.DocumentNode.SelectNodes("//li[contains(@class, 'jobs-search-results__list-item')]")?.ToList(),
			() => doc.DocumentNode.SelectNodes("//div[contains(@class, 'job-card-container')]")?.ToList(),
			() => doc.DocumentNode.SelectNodes("//div[contains(@class, 'jobs-search-results__list-item')]")?.ToList(),
			() => doc.DocumentNode.SelectNodes("//li[contains(@class, 'job-card')]")?.ToList(),
			() => doc.DocumentNode.SelectNodes("//div[@data-job-id]")?.ToList(),
		};

		foreach (Func<List<HtmlNode>?> strategy in strategies)
		{
			List<HtmlNode>? nodes = strategy();
			if (nodes != null && nodes.Count > 0)
			{
				Log.Debug("Found job cards using a fallback selector");
				return nodes;
			}
		}

		return null;
	}

	private static void ParseSalary(string salaryText, Job job)
	{
		MatchCollection numbers = System.Text.RegularExpressions.Regex.Matches(
			salaryText, @"[\d,]+");

		if (numbers.Count >= 2)
		{
			if (decimal.TryParse(
				numbers[0].Value.Replace(
					",",
					string.Empty,
					StringComparison.InvariantCultureIgnoreCase),
				out decimal min))
			{
				job.SalaryMin = min;
			}

			if (decimal.TryParse(
				numbers[1].Value.Replace(
				",", string.Empty, StringComparison.InvariantCultureIgnoreCase),
				out decimal max))
			{
				job.SalaryMax = max;
			}
		}

		if (salaryText.Contains(
			'¥', StringComparison.InvariantCultureIgnoreCase) ||
			salaryText.Contains("jpy", StringComparison.InvariantCultureIgnoreCase))
		{
			job.SalaryCurrency = "JPY";
		}
		else if (salaryText.Contains(
			'$', StringComparison.InvariantCultureIgnoreCase) ||
			salaryText.Contains("usd", StringComparison.InvariantCultureIgnoreCase))
		{
			job.SalaryCurrency = "USD";
		}
	}

	private static bool SetPostingIdentity(Job job, HtmlNode card)
	{
		IEnumerable<string> addresses = card.Descendants("a")
			.Select(link => link.GetAttributeValue("href", string.Empty));
		string fallback = card.GetAttributeValue("data-job-id", string.Empty);
		string? identifier = LinkedInJobLinks.FindIdentifier(addresses, fallback);
		if (identifier == null)
		{
			return false;
		}

		job.SourceJobId = identifier;
		Uri destination = LinkedInJobLinks.GetCanonicalUrl(identifier);
		job.SourceUrl = destination.AbsoluteUri;
		return true;
	}

	private async Task FetchJobDetailsAsync(Job job)
	{
		if (string.IsNullOrEmpty(job.SourceUrl))
		{
			return;
		}

		try
		{
			Uri postingAddress = new Uri(job.SourceUrl, UriKind.Absolute);
			INavigation navigation = driver.Navigate();
			await navigation.GoToUrlAsync(postingAddress)
				.ConfigureAwait(false);
			await Task.Delay(3000).ConfigureAwait(false);

			// Scroll to load full description
			((IJavaScriptExecutor)driver).ExecuteScript("window.scrollTo(0, document.body.scrollHeight);");
			await Task.Delay(1000).ConfigureAwait(false);

			string pageSource = driver.PageSource;
			HtmlDocument doc = new HtmlDocument();
			doc.LoadHtml(pageSource);

			// Extract full description
			HtmlNode? descNode = doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'jobs-description__content')]")
				?? doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'description__text')]")
				?? doc.DocumentNode.SelectSingleNode("//section[contains(@class, 'description')]");

			if (descNode != null)
			{
				job.Description = HtmlText.Normalize(descNode.InnerText);
			}

			// Extract job criteria (seniority, job type, etc.)
			HtmlNodeCollection? criteriaNodes = doc.DocumentNode.SelectNodes(
				"//li[contains(@class, 'job-criteria__item')]");
			if (criteriaNodes != null)
			{
				foreach (HtmlNode? node in criteriaNodes)
				{
					string text = node.InnerText;

					if (text.Contains("employment type", StringComparison.InvariantCultureIgnoreCase))
					{
						HtmlNode? valueNode = node.SelectSingleNode(".//span[contains(@class, 'job-criteria__text')]");
						if (valueNode != null)
						{
							job.JobType = HtmlText.Normalize(valueNode.InnerText);
						}
					}
				}
			}

			// Try to extract salary if present
			HtmlNode? salaryNode = doc.DocumentNode.SelectSingleNode("//*[contains(@class, 'salary')]");
			if (salaryNode != null)
			{
				ParseSalary(salaryNode.InnerText, job);
			}
		}
		catch (Exception exception) when
			(exception is UriFormatException or
				WebDriverException)
		{
			Type exceptionClass = exception.GetType();
			string exceptionType = exceptionClass.Name;
			Log.Warning(
				"LinkedIn details unavailable ({ErrorType})",
				exceptionType);
		}
	}

	private Job? ParseJobCard(HtmlNode card)
	{
		Job job = new Job
		{
			Source = SourceName,
			DateScraped = DateTime.UtcNow,
			JobType = "Full-time"
		};

		// Extract job title
		HtmlNode? titleNode = card.SelectSingleNode(".//h3[contains(@class, 'job-card-list__title')]")
			?? card.SelectSingleNode(".//a[contains(@class, 'job-card-container__link')]")
			?? card.SelectSingleNode(".//span[contains(@class, 'job-card-container__title')]")
			?? card.SelectSingleNode(".//h3");

		if (titleNode != null)
		{
			job.Title = HtmlText.Normalize(titleNode.InnerText);
		}

		// Extract company
		HtmlNode? companyNode = card.SelectSingleNode(".//h4[contains(@class, 'job-card-container__company-name')]")
			?? card.SelectSingleNode(".//a[contains(@class, 'job-card-container__company-name')]")
			?? card.SelectSingleNode(".//span[contains(@class, 'job-card-container__company-name')]")
			?? card.SelectSingleNode(".//h4");

		if (companyNode != null)
		{
			job.Company = HtmlText.Normalize(companyNode.InnerText);
		}

		// Extract location
		HtmlNode? locationNode = card.SelectSingleNode(".//span[contains(@class, 'job-card-container__metadata-item')]")
			?? card.SelectSingleNode(".//*[contains(@class, 'location')]");

		if (locationNode != null)
		{
			job.Location = HtmlText.Normalize(locationNode.InnerText);
		}

		if (!SetPostingIdentity(job, card))
		{
			return null;
		}

		// Extract posted date
		HtmlNode? dateNode = card.SelectSingleNode(".//time")
			?? card.SelectSingleNode(".//*[contains(@class, 'time')]");

		job.DatePosted = RelativeDateParser.Parse(
			dateNode?.InnerText, DateTime.UtcNow);

		return job;
	}
}
