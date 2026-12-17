/////////////////////////////////////////////////////////////////////////////
// <copyright file="EmailImportServiceTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library;
using DigitalZenWorks.JobsDb.Library.EmailImport;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

/// <summary>
/// Covers email import, job updates, and per-message transactions.
/// </summary>
[TestFixture]
internal sealed class EmailImportServiceTests : EmailImportTestSupport
{
	/// <summary>
	/// Checks that an import is repeatable and visible to job queries.
	/// </summary>
	/// <returns>A task that completes when the assertions finish.</returns>
	[Test]
	public async Task ImportDirectory_IsRepeatableAndVisibleToQueries()
	{
		string card = CreateCard("123", "Developer", "Company");
		WriteMessage("first.eml", card);
		WriteMessage("second.eml", card);
		using LibraryManager library = CreateLibrary();

		EmailImportBatchResult first =
			await LibraryManager.ImportEmailsAsync(ImportDirectory, TestDbPath)
				.ConfigureAwait(false);
		EmailImportBatchResult repeated =
			await LibraryManager.ImportEmailsAsync(ImportDirectory, TestDbPath)
				.ConfigureAwait(false);
		List<Job> jobs = await library.JobQueries.GetJobsAsync()
			.ConfigureAwait(false);

		Assert.That(first.Added, Is.EqualTo(1));
		Assert.That(first.Unchanged, Is.EqualTo(1));
		Assert.That(repeated.Added, Is.Zero);
		Assert.That(repeated.Updated, Is.Zero);
		Assert.That(repeated.Unchanged, Is.EqualTo(2));
		Assert.That(jobs, Has.Count.EqualTo(1));
		Assert.That(jobs[0].Title, Is.EqualTo("Developer"));
	}

	/// <summary>
	/// Verifies that the registered Indeed sender saves stable postings.
	/// </summary>
	/// <returns>A task that completes when the assertions finish.</returns>
	[Test]
	public async Task ImportDirectory_RoutesIndeedAndReportsPartialAlert()
	{
		const string id = "0123456789abcdef";
		string organicUrl = "https://www.indeed.com/rc/clk/dl?jk=" + id;
		string sponsoredUrl = "https://www.indeed.com/pagead/clk/dl?ad=opaque";
		string template = "<table><tr><td><h2>" +
			"<a class='strong-text-link' href='{0}'>Engineer</a>" +
			"</h2></td></tr><tr><td><p>Company</p><p>Tokyo</p></td>" +
			"</tr></table>";
		string html = string.Format(
			CultureInfo.InvariantCulture, template, organicUrl);
		html += string.Format(
			CultureInfo.InvariantCulture, template, sponsoredUrl);
		WriteMessage("indeed.eml", html, IndeedEmailParser.JobAlertSender);

		EmailImportBatchResult first = await LibraryManager
			.ImportEmailsAsync(ImportDirectory, TestDbPath)
			.ConfigureAwait(false);
		EmailImportBatchResult repeated = await LibraryManager
			.ImportEmailsAsync(ImportDirectory, TestDbPath)
			.ConfigureAwait(false);

		Assert.That(first.Added, Is.EqualTo(1));
		Assert.That(first.NeedsReview, Is.EqualTo(1));
		Assert.That(repeated.Added, Is.Zero);
		Assert.That(repeated.Unchanged, Is.EqualTo(1));
		string processed = Path.Combine(ImportDirectory, "processed.txt");
		string unprocessed = Path.Combine(ImportDirectory, "unprocessed.txt");
		string[] processedIds = await File.ReadAllLinesAsync(processed)
			.ConfigureAwait(false);
		Assert.That(processedIds, Is.Empty);
		string[] expected = { "indeed" };
		string[] unprocessedIds = await File.ReadAllLinesAsync(unprocessed)
			.ConfigureAwait(false);
		Assert.That(unprocessedIds, Is.EqualTo(expected));
		using JobsDbContext reader = new JobsDbContext(TestDbPath);
		Job stored = reader.Jobs.Single();
		Assert.That(stored.Source, Is.EqualTo("Indeed"));
		Assert.That(stored.SourceJobId, Is.EqualTo(id));
	}

	/// <summary>
	/// Checks that Startup Jobs digests import canonical, distinct postings.
	/// </summary>
	/// <returns>A task that completes after checking the stored posting.</returns>
	[Test]
	public async Task ImportDirectory_RoutesStartupJobsAndDecodesPosting()
	{
		const string Destination =
			"https://startup.jobs/software-engineer-example-company-12345" +
			"?utm_source=mailer";
		string escaped = Uri.EscapeDataString(Destination);
		string tracked = $"https://link.startup.jobs/CL0/{escaped}/1/message/token";
		string card = $"""
			<table><tr>
			<td><a href="{tracked}"><img alt="Example Company"></a></td>
			<td><a href="{tracked}">Software Engineer</a>
			<a href="{tracked}">
				Example Company &bull; Full-Time &ndash; Tokyo &bull; Remote
			</a>
			<div><a href="{tracked}">Apply</a></div></td>
			</tr></table>
			""";
		WriteMessage(
			"startup.eml", card + card, StartupJobsEmailParser.JobAlertSender);

		using LibraryManager library = CreateLibrary();
		EmailImportBatchResult batch = await library.EmailImports
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);
		List<Job> jobs = await library.JobQueries.GetJobsAsync()
			.ConfigureAwait(false);
		Job posting = jobs.Single();

		Assert.That(batch.Added, Is.EqualTo(1));
		Assert.That(batch.Failed, Is.Zero);
		Assert.That(batch.NeedsReview, Is.Zero);
		Assert.That(posting.Source, Is.EqualTo("Startup Jobs"));
		Assert.That(posting.SourceJobId, Is.EqualTo("12345"));
		Assert.That(posting.Title, Is.EqualTo("Software Engineer"));
		Assert.That(posting.Company, Is.EqualTo("Example Company"));
		Assert.That(posting.Location, Is.EqualTo("Tokyo"));
		Assert.That(posting.SourceUrl, Is.EqualTo(
			"https://startup.jobs/software-engineer-example-company-12345"));
	}

	/// <summary>
	/// Checks that a Remogu alert imports and preserves a known client.
	/// </summary>
	/// <returns>A task that completes after verifying the fresh summary.</returns>
	[Test]
	public async Task ImportDirectory_RoutesRemoguAndPreservesKnownClient()
	{
		const string Destination =
			"https://remogu.jp/job/12345/?utm_source=email";
		string escaped = Uri.EscapeDataString(Destination);
		string tracked = $"https://e.remogu.jp/CL0/{escaped}/1/message/token";
		string card = $"<a href='{tracked}'>&#12304;Remote&#12305; Engineer</a>";
		WriteMessage("remogu.eml", card + card, RemoguEmailParser.JobAlertSender);

		using LibraryManager library = CreateLibrary();
		EmailImportBatchResult first = await library.EmailImports
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);
		using JobsDbContext preparation = new JobsDbContext(TestDbPath);
		Job original = await preparation.Jobs.SingleAsync().ConfigureAwait(false);
		Assert.That(first.Added, Is.EqualTo(1));
		Assert.That(first.NeedsReview, Is.Zero);
		Assert.That(original.Source, Is.EqualTo("Remogu"));
		Assert.That(original.SourceJobId, Is.EqualTo("12345"));
		Assert.That(original.Title, Is.EqualTo("\u3010Remote\u3011 Engineer"));
		Assert.That(original.Company, Is.EqualTo("Remogu (agency)"));
		Assert.That(original.SourceUrl, Is.EqualTo("https://remogu.jp/job/12345/"));

		original.Company = "Known Client";
		await preparation.SaveChangesAsync().ConfigureAwait(false);
		string updated = $"<a href='{tracked}'>Senior Engineer</a>";
		WriteMessage(
			"remogu.eml",
			updated,
			RemoguEmailParser.JobAlertSender,
			"Wed, 18 Nov 2026 09:00:00 +0000");
		EmailImportBatchResult second = await library.EmailImports
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);
		List<Job> jobs = await library.JobQueries.GetJobsAsync()
			.ConfigureAwait(false);
		Job saved = jobs.Single();

		Assert.That(second.Updated, Is.EqualTo(1));
		Assert.That(saved.Company, Is.EqualTo("Known Client"));
		Assert.That(saved.Title, Is.EqualTo("Senior Engineer"));
	}

	/// <summary>
	/// Checks both DirectlyApply link forms and an unreadable card.
	/// </summary>
	/// <returns>A task that completes after checking the stored postings.</returns>
	[Test]
	public async Task ImportDirectory_RoutesDirectlyApplyAndReportsBadCards()
	{
		const string PostingId = "0123456789abcdef01234567";
		const string ApplyId = "abcdef0123456789abcdef01";
		string originalUrl = "https://directlyapply.com/job/" + PostingId +
			"?utm_campaign=matches";
		string applyUrl = "https://apply.directlyapply.com/" + ApplyId +
			"?eId=example";
		string directToken = Base64Url.EncodeToString(
			Encoding.UTF8.GetBytes(originalUrl));
		string applyToken = Base64Url.EncodeToString(
			Encoding.UTF8.GetBytes(applyUrl));
		const string Template = """
			<td><p class="white-text job-title">
				<a href="https://tr.directlyapply.com/t/c/example?u={0}">
					{1}</a></p>
			<p class="muted-text">Example Company &bull; Tokyo</p></td>
			""";
		string firstCard = string.Format(
			CultureInfo.InvariantCulture, Template, directToken, "Engineer");
		string secondCard = string.Format(
			CultureInfo.InvariantCulture, Template, applyToken, "Analyst");
		string invalidCard = string.Format(
			CultureInfo.InvariantCulture, Template, "!", "Invalid");
		string html = "<table><tr>" +
			firstCard + firstCard + secondCard + invalidCard + "</tr></table>";
		WriteMessage(
			"directlyapply.eml", html, DirectlyApplyEmailParser.JobAlertSender);

		using LibraryManager library = CreateLibrary();
		EmailImportBatchResult batch = await library.EmailImports
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);
		List<Job> jobs = await library.JobQueries.GetJobsAsync()
			.ConfigureAwait(false);
		Job posting = jobs.Single(job => job.SourceJobId == PostingId);
		Job application = jobs.Single(job => job.SourceJobId == ApplyId);

		Assert.That(batch.Added, Is.EqualTo(2));
		Assert.That(batch.Failed, Is.Zero);
		Assert.That(batch.NeedsReview, Is.EqualTo(1));
		Assert.That(posting.Source, Is.EqualTo("DirectlyApply"));
		Assert.That(posting.Title, Is.EqualTo("Engineer"));
		Assert.That(posting.Company, Is.EqualTo("Example Company"));
		Assert.That(posting.Location, Is.EqualTo("Tokyo"));
		Assert.That(posting.SourceUrl, Is.EqualTo(
			"https://directlyapply.com/job/" + PostingId));
		Assert.That(application.SourceUrl, Is.EqualTo(
			"https://directlyapply.com/job/" + ApplyId));
	}

	/// <summary>
	/// Checks that Microsoft Careers alerts decode the correct job card.
	/// </summary>
	/// <returns>A task that completes after checking the saved posting.</returns>
	[Test]
	public async Task ImportDirectory_RoutesMicrosoftCareersRecommendations()
	{
		const string PostingUrl = "https://apply.careers.microsoft.com" +
			"/careerhub/explore/jobs/123456?domain=microsoft.com";
		string destination = PostingUrl + "&utm_source=alert&profile_type=talent";
		string escaped = Uri.EscapeDataString(destination);
		string tracking = "https://microsoft.eightfold.ai/vsimp?d=example" +
			"&amp;n=" + escaped;
		string html = $"""
			<table><tr><td>
				<p>Senior Engineer</p>
				<table><tr><td><p>Seattle | Redmond</p></td></tr></table>
				<table><tr><td><p>Relevant Skills</p></td></tr></table>
				<table><tr><td>
					<a href="{tracking}"><span> Apply Now </span></a>
				</td></tr></table>
			</td></tr></table>
			""";
		WriteMessage(
			"microsoft.eml", html, MicrosoftCareersEmailParser.JobAlertSender);

		using LibraryManager library = CreateLibrary();
		EmailImportBatchResult batch = await library.EmailImports
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);
		List<Job> jobs = await library.JobQueries.GetJobsAsync()
			.ConfigureAwait(false);
		Job posting = jobs.Single();

		Assert.That(batch.Added, Is.EqualTo(1));
		Assert.That(batch.NeedsReview, Is.Zero);
		Assert.That(posting.Source, Is.EqualTo("Microsoft Careers"));
		Assert.That(posting.SourceJobId, Is.EqualTo("123456"));
		Assert.That(posting.Title, Is.EqualTo("Senior Engineer"));
		Assert.That(posting.Company, Is.EqualTo("Microsoft"));
		Assert.That(posting.Location, Is.EqualTo("Seattle | Redmond"));
		Assert.That(posting.SourceUrl, Is.EqualTo(PostingUrl));
	}

	/// <summary>
	/// Checks that Lensa alerts merge by posting ID and keep URLs unresolved.
	/// </summary>
	/// <returns>A task that completes when the assertions finish.</returns>
	[Test]
	public async Task ImportDirectory_RoutesAndMergesLensaLeads()
	{
		string identifier = new string('a', 64);
		string gateway = "https://lensa.com/cgw/placeholder?jpsdbid=" +
			identifier;
		string card = """
			<a href="{0}"><table>
				<tr><td><table>
					<tr><td rowspan="2"><img alt="Logo"></td><td>Acme</td></tr>
					<tr><td>Software Engineer</td></tr>
				</table></td></tr>
				<tr><td><div>Estimated salary</div></td></tr>
				<tr><td><table><tr><td>Remote</td></tr></table></td></tr>
			</table></a>
			""";
		string first = string.Format(
			CultureInfo.InvariantCulture, card, gateway);
		string second = first.Replace(
			"placeholder", "different", StringComparison.Ordinal);
		WriteMessage("lensa-first.eml", first, "jobalert@lensa.com");
		WriteMessage(
			"lensa-second.eml", second, "lensa24=lensa.com@mg3.lensa.com");

		using LibraryManager library = CreateLibrary();
		EmailImportBatchResult batch = await library.EmailImports
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);
		List<Job> jobs = await library.JobQueries.GetJobsAsync()
			.ConfigureAwait(false);
		string? message = batch.Results[0].Message;
		Assert.That(batch.Added, Is.EqualTo(1), message);
		Assert.That(batch.Unchanged, Is.EqualTo(1));
		Job posting = jobs.Single();
		Assert.That(posting.SourceJobId, Is.EqualTo(identifier));
		Assert.That(posting.SourceUrl, Is.Null);
		Assert.That(posting.Title, Is.EqualTo("Software Engineer"));
		Assert.That(posting.Company, Is.EqualTo("Acme"));
		Assert.That(posting.Location, Is.EqualTo("Remote"));

		const string EmployerUrl = "https://acme.example/careers/engineer";
		using JobsDbContext context = new JobsDbContext(TestDbPath);
		JobRepository repository = new JobRepository(context);
		posting.SourceUrl = EmployerUrl;
		await repository.UpdateAsync(posting).ConfigureAwait(false);

		string latest = first.Replace(
			"Software Engineer", "Senior Engineer", StringComparison.Ordinal);
		WriteMessage(
			"lensa-latest.eml",
			latest,
			"jobalert@lensa.com",
			"Wed, 18 Nov 2026 09:00:00 +0000");
		EmailImportBatchResult refreshed = await library.EmailImports
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);
		jobs = await library.JobQueries.GetJobsAsync().ConfigureAwait(false);
		posting = jobs.Single();

		Assert.That(refreshed.Updated, Is.EqualTo(1));
		Assert.That(posting.Title, Is.EqualTo("Senior Engineer"));
		Assert.That(posting.SourceUrl, Is.EqualTo(EmployerUrl));
	}

	/// <summary>
	/// Checks that an import preserves richer details and application data.
	/// </summary>
	/// <returns>A task that completes when the assertions finish.</returns>
	[Test]
	public async Task ImportDirectory_PreservesRicherAndApplicationData()
	{
		using JobsDbContext preparation = new JobsDbContext(TestDbPath);
		JobRepository repository = new JobRepository(preparation);
		Job existing = CreateTestJob();
		existing.Source = "LinkedIn";
		existing.SourceJobId = "123";
		existing.Status = ApplicationStatus.Applied;
		existing.Notes = "Keep my notes";
		existing.Priority = 4;
		existing.IsArchived = true;
		existing.SalaryMin = 123000;
		DateTime originalDate = existing.DatePosted;
		await repository.AddAsync(existing).ConfigureAwait(false);
		WriteMessage("message.eml", CreateCard("123", "New Title", "New Co"));

		EmailImportBatchResult results = await CreateImportService()
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);

		using JobsDbContext reader = new JobsDbContext(TestDbPath);
		Job stored = reader.Jobs.Single();
		Assert.That(results.Results.Single().Updated, Is.EqualTo(1));
		Assert.That(stored.Title, Is.EqualTo("New Title"));
		Assert.That(stored.Company, Is.EqualTo("New Co"));
		Assert.That(stored.Description, Is.EqualTo(existing.Description));
		Assert.That(stored.Requirements, Is.EqualTo(existing.Requirements));
		Assert.That(stored.SalaryMin, Is.EqualTo(123000));
		Assert.That(stored.Notes, Is.EqualTo("Keep my notes"));
		Assert.That(stored.Status, Is.EqualTo(ApplicationStatus.Applied));
		Assert.That(stored.Priority, Is.EqualTo(4));
		Assert.That(stored.IsArchived, Is.True);
		Assert.That(stored.DatePosted, Is.EqualTo(originalDate));
	}

	/// <summary>
	/// Checks that the latest email controls the posting summary across runs.
	/// </summary>
	/// <returns>A task that completes after checking the stored posting.</returns>
	[Test]
	public async Task ImportDirectory_PrefersLatestEmailAcrossRuns()
	{
		const string Filename = "message.eml";
		string first = CreateCard("123", "Original", "Company");
		WriteMessage(Filename, first, sentOn: "Tue, 17 Nov 2026 09:00:00 +0000");
		await CreateImportService().ImportDirectoryAsync(ImportDirectory)
			.ConfigureAwait(false);

		string latest = CreateCard("123", "Updated", "Company");
		WriteMessage(Filename, latest, sentOn: "Wed, 18 Nov 2026 09:00:00 +0000");
		EmailImportBatchResult updated = await CreateImportService()
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);

		WriteMessage(Filename, latest, sentOn: "Fri, 20 Nov 2026 09:00:00 +0000");
		EmailImportBatchResult sameSummary = await CreateImportService()
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);

		WriteMessage(Filename, first, sentOn: "Thu, 19 Nov 2026 09:00:00 +0000");
		EmailImportBatchResult stale = await CreateImportService()
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);

		using JobsDbContext context = new JobsDbContext(TestDbPath);
		Job stored = await context.Jobs.SingleAsync().ConfigureAwait(false);

		Assert.That(updated.Updated, Is.EqualTo(1));
		Assert.That(sameSummary.Unchanged, Is.EqualTo(1));
		Assert.That(stale.Unchanged, Is.EqualTo(1));
		Assert.That(stored.Title, Is.EqualTo("Updated"));
	}

	/// <summary>
	/// Checks that ignored, failed, and review items are reported separately.
	/// </summary>
	/// <returns>A task that completes when the assertions finish.</returns>
	[Test]
	public async Task ImportDirectory_ReportsIgnoredFailedAndReviewItems()
	{
		WriteMessage("valid.eml", CreateCard("123", "Developer", "Company"));
		WriteMessage("review.eml", CreateCard("456", "Engineer", null));
		WriteMessage(
			"other.eml", "<body>Other provider</body>", "jobs@dice.com");
		string partial = CreateCard("987", "Architect", "Company") +
			"<a class='font-bold' " +
			"href='https://www.linkedin.com/jobs/view/7'>Incomplete card</a>";
		WriteMessage("partial.eml", partial);
		string processed = Path.Combine(ImportDirectory, "processed.txt");
		await File.WriteAllTextAsync(processed, "stale-id")
			.ConfigureAwait(false);
		await File.WriteAllTextAsync(
			Path.Combine(ImportDirectory, "unknown.eml"), "Unknown")
			.ConfigureAwait(false);
		await File.WriteAllTextAsync(
			Path.Combine(ImportDirectory, "broken.eml"),
			"From: jobs@example.com\r\nDate: bad timestamp\r\n\r\nBody")
			.ConfigureAwait(false);

		EmailImportBatchResult results = await CreateImportService()
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);

		Assert.That(results.Ignored, Is.EqualTo(1));
		Assert.That(results.Failed, Is.EqualTo(2));
		Assert.That(results.NeedsReview, Is.EqualTo(2));
		Assert.That(results.Added, Is.EqualTo(2));
		using JobsDbContext reader = new JobsDbContext(TestDbPath);
		Assert.That(reader.Jobs.Count(), Is.EqualTo(2));
		string unprocessed = Path.Combine(ImportDirectory, "unprocessed.txt");
		string[] accepted = { "valid" };
		string[] rejected =
		{
			"broken", "other", "partial", "review", "unknown"
		};
		string[] processedIds = await File.ReadAllLinesAsync(processed)
			.ConfigureAwait(false);
		Assert.That(processedIds, Is.EqualTo(accepted));
		string[] unprocessedIds = await File.ReadAllLinesAsync(unprocessed)
			.ConfigureAwait(false);
		Assert.That(unprocessedIds, Is.EqualTo(rejected));
	}

	/// <summary>
	/// Checks that an absent incoming location preserves the stored location.
	/// </summary>
	/// <returns>A task that completes when the assertions finish.</returns>
	[Test]
	public async Task ImportDirectory_MissingLocationPreservesStoredValue()
	{
		using JobsDbContext preparation = new JobsDbContext(TestDbPath);
		JobRepository repository = new JobRepository(preparation);
		Job existing = CreateTestJob();
		existing.Source = "LinkedIn";
		existing.SourceJobId = "123";
		existing.Location = "Keep location";
		await repository.AddAsync(existing).ConfigureAwait(false);
		string html = CreateCard("123", "New title", "Company");
		html = html.Replace(
			" &middot; Tokyo", string.Empty, StringComparison.Ordinal);
		WriteMessage("message.eml", html);

		await CreateImportService().ImportDirectoryAsync(ImportDirectory)
			.ConfigureAwait(false);

		using JobsDbContext reader = new JobsDbContext(TestDbPath);
		Assert.That(reader.Jobs.Single().Location, Is.EqualTo("Keep location"));
	}

	/// <summary>
	/// Checks that a failed message rolls back and later messages still import.
	/// </summary>
	/// <returns>A task that completes when the assertions finish.</returns>
	[Test]
	public async Task ImportDirectory_RollsBackFailedMessageAndContinues()
	{
		using (JobsDbContext preparation = new JobsDbContext(TestDbPath))
		{
			const string trigger = "CREATE TRIGGER RejectJob BEFORE INSERT " +
				"ON Jobs WHEN NEW.sourceJobId = '456' BEGIN " +
				"SELECT RAISE(ABORT, 'Rejected test job'); END;";
			await preparation.Database.ExecuteSqlRawAsync(trigger)
				.ConfigureAwait(false);
		}

		string rejectedMessage = CreateCard("123", "First", "Company") +
			CreateCard("456", "Rejected", "Company");
		WriteMessage("first.eml", rejectedMessage);
		WriteMessage("second.eml", CreateCard("789", "Accepted", "Company"));

		EmailImportBatchResult results = await CreateImportService()
			.ImportDirectoryAsync(ImportDirectory).ConfigureAwait(false);

		Assert.That(
			results.Results[0].Status, Is.EqualTo(EmailImportStatus.Failed));
		Assert.That(results.Results[0].Added, Is.Zero);
		Assert.That(results.Results[1].Added, Is.EqualTo(1));
		using JobsDbContext reader = new JobsDbContext(TestDbPath);
		Assert.That(reader.Jobs.Single().SourceJobId, Is.EqualTo("789"));
	}
}
