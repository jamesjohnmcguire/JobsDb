/////////////////////////////////////////////////////////////////////////////
// <copyright file="TokyoDevScraperTests.cs" company="Digital Zen Works">
// Copyright c 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using Moq;
using NUnit.Framework;

/// <summary>
/// Covers the scraping flow shared by HTTP and browser page readers.
/// </summary>
[TestFixture]
internal sealed class TokyoDevScraperTests
{
	private const string PostingPath = "/companies/acme/jobs/developer";
	private const string Listings =
		"<a href='/companies/acme/jobs/developer'>Developer</a>" +
		"<a href='/companies/acme/jobs/developer?source=alert'>Duplicate</a>" +
		"<a href='/companies/acme'>Company</a>";

	/// <summary>
	/// Checks deduplication and saves listing details from shared parsing.
	/// </summary>
	/// <returns>A task that completes after checking the import.</returns>
	[Test]
	public async Task ScrapePages_SavesOnePostingFromDuplicateLinks()
	{
		Mock<IJobRepository> repository = new Mock<IJobRepository>();
		repository.Setup(store => store.AddAsync(It.IsAny<Job>()))
			.ReturnsAsync((Job job) => job);
		TokyoDevScraper scraper = new TokyoDevScraper(
			repository.Object, Mock.Of<ICredentialRepository>());
		List<string> requested = new List<string>();

		ScraperResult result = await scraper.ScrapePagesAsync(address =>
		{
			requested.Add(address.AbsolutePath);
			if (address.AbsolutePath == "/jobs")
			{
				return Task.FromResult(Listings);
			}

			return Task.FromResult(
				"<h1>Software Developer</h1>" +
				"<a href='/companies/acme'>Acme</a>" +
				"<section class='description'>Build tools.</section>");
		}).ConfigureAwait(false);

		string[] expected = { "/jobs", PostingPath };
		Assert.That(requested, Is.EqualTo(expected));
		Assert.That(result.Success, Is.True);
		Assert.That(result.JobsAdded, Is.EqualTo(1));
		Assert.That(result.Errors, Is.Empty);
		Job job = result.Jobs[0];
		Assert.That(job.SourceJobId, Is.EqualTo(PostingPath));
		Assert.That(job.Title, Is.EqualTo("Software Developer"));
		Assert.That(job.Company, Is.EqualTo("Acme"));
		Assert.That(job.Description, Is.EqualTo("Build tools."));
	}

	/// <summary>
	/// Verifies that unusable detail responses preserve known information.
	/// </summary>
	/// <param name="unexpectedHtml">Whether the page is unrelated.</param>
	/// <returns>A task that completes after checking the saved job.</returns>
	[TestCase(false)]
	[TestCase(true)]
	public async Task ScrapePages_FailedDetailsPreserveStoredFields(
		bool unexpectedHtml)
	{
		Job saved = new Job
		{
			Title = "Previous title",
			Source = "TokyoDev",
			SourceJobId = PostingPath,
			Company = "Acme",
			Description = "Previously saved text",
			Status = ApplicationStatus.Applied
		};
		Mock<IJobRepository> repository = new Mock<IJobRepository>();
		repository.Setup(store => store.GetBySourceIdAsync(
			"TokyoDev", PostingPath))
			.ReturnsAsync(saved);
		repository.Setup(store => store.UpdateAsync(saved)).ReturnsAsync(saved);
		TokyoDevScraper scraper = new TokyoDevScraper(
			repository.Object, Mock.Of<ICredentialRepository>());

		ScraperResult result = await scraper.ScrapePagesAsync(
			address => ReadPartialPageAsync(address, unexpectedHtml))
			.ConfigureAwait(false);

		Assert.That(result.JobsUpdated, Is.EqualTo(1));
		Assert.That(result.Errors, Has.Count.EqualTo(1));
		Assert.That(saved.Description, Is.EqualTo("Previously saved text"));
		Assert.That(saved.Company, Is.EqualTo("Acme"));
		Assert.That(saved.Title, Is.EqualTo("Developer"));
		Assert.That(saved.Status, Is.EqualTo(ApplicationStatus.Applied));
	}

	private static Task<string> ReadPartialPageAsync(
		Uri address, bool unexpectedHtml)
	{
		if (address.AbsolutePath == "/jobs")
		{
			return Task.FromResult(Listings);
		}

		if (unexpectedHtml)
		{
			return Task.FromResult("<h1>Unexpected page</h1>");
		}

		return Task.FromException<string>(
			new HttpRequestException("Details are unavailable."));
	}
}
