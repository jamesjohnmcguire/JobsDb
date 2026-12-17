/////////////////////////////////////////////////////////////////////////////
// <copyright file="EmailImportService.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

/// <summary>
/// Coordinates extraction and a separate write scope per message.
/// </summary>
internal sealed class EmailImportService : IEmailImportService
{
	private readonly Func<JobsDbContext> createContext;
	private readonly IEmailJobParser parser;

	/// <summary>
	/// Initializes a new instance of the <see cref="EmailImportService"/>
	/// class.
	/// </summary>
	/// <param name="createContext">
	/// Creates a database context for each message write.
	/// </param>
	/// <param name="parser">
	/// Extracts job candidates from a supported message.
	/// </param>
	public EmailImportService(
		Func<JobsDbContext> createContext, IEmailJobParser parser)
	{
		this.createContext = createContext;
		this.parser = parser;
	}

	private enum CandidateStatus
	{
		Added,
		Updated,
		Unchanged,
		NeedsReview
	}

	/// <inheritdoc/>
	public async Task<EmailImportBatchResult> ImportDirectoryAsync(
		string directoryPath)
	{
		IReadOnlyList<EmailReadResult> emails =
			ExportedEmailReader.ReadDirectory(directoryPath);
		List<EmailImportResult> results = [];

		foreach (EmailReadResult email in emails)
		{
			EmailImportResult result =
				await ImportEmailAsync(email).ConfigureAwait(false);
			results.Add(result);
		}

		EmailImportReports.Write(directoryPath, results);
		EmailImportBatchResult resultsBatch =
			new EmailImportBatchResult(results);

		return resultsBatch;
	}

	private static EmailImportResult NoWrites(
		string sourceName, EmailImportStatus status, string? message)
	{
		return new EmailImportResult(sourceName, status, 0, 0, 0, message);
	}

	private static async Task<List<CandidateStatus>> WriteCandidatesAsync(
		JobsDbContext context,
		IJobRepository repository,
		IReadOnlyList<EmailJobCandidate> candidates,
		long sentOnUtcTicks)
	{
		List<CandidateStatus> outcomes = new List<CandidateStatus>();

		foreach (EmailJobCandidate candidate in candidates)
		{
			CandidateStatus outcome =
				await ImportCandidateAsync(
					context, repository, candidate, sentOnUtcTicks)
					.ConfigureAwait(false);

			outcomes.Add(outcome);
		}

		return outcomes;
	}

	private static async Task<CandidateStatus> ImportCandidateAsync(
		JobsDbContext context,
		IJobRepository repository,
		EmailJobCandidate candidate,
		long sentOnUtcTicks)
	{
		string? company = candidate.Company;
		string? agency = candidate.ListingAgency;

		if (string.IsNullOrWhiteSpace(company) &&
			string.IsNullOrWhiteSpace(agency))
		{
			return CandidateStatus.NeedsReview;
		}

		Job? existing = await repository.GetBySourceIdAsync(
			candidate.Source, candidate.SourceJobId).ConfigureAwait(false);

		if (string.IsNullOrWhiteSpace(company))
		{
			company = existing?.Company;
			if (string.IsNullOrWhiteSpace(company))
			{
				company = agency;
			}
		}

		if (string.IsNullOrWhiteSpace(company))
		{
			return CandidateStatus.NeedsReview;
		}

		CandidateStatus outcome;

		if (existing == null)
		{
			Job job = CreateJob(candidate, company);
			await repository.AddAsync(job).ConfigureAwait(false);

			await SaveEmailTimestampAsync(context, job.Id, sentOnUtcTicks)
				.ConfigureAwait(false);
			outcome = CandidateStatus.Added;
		}
		else
		{
			outcome = await UpdateExistingAsync(
				context,
				repository,
				existing,
				candidate,
				company,
				sentOnUtcTicks).ConfigureAwait(false);
		}

		return outcome;
	}

	private static Job CreateJob(EmailJobCandidate candidate, string company)
	{
		return new Job
		{
			Title = candidate.Title,
			Company = company,
			Location = candidate.Location,
			Source = candidate.Source,
			SourceJobId = candidate.SourceJobId,
			SourceUrl = candidate.SourceUrl?.AbsoluteUri,
			DatePosted = candidate.DatePosted,
			Status = ApplicationStatus.NotApplied
		};
	}

	private static bool HasSummaryChanges(
		Job existing, EmailJobCandidate candidate, string company)
	{
		bool locationChanged = !string.IsNullOrWhiteSpace(candidate.Location) &&
			existing.Location != candidate.Location;

		string? address = candidate.SourceUrl?.AbsoluteUri;
		bool addressChanged = address != null && existing.SourceUrl != address;

		return existing.Title != candidate.Title ||
			existing.Company != company ||
			addressChanged ||
			locationChanged;
	}

	private static void ApplySummary(
		Job existing, EmailJobCandidate candidate, string company)
	{
		existing.Title = candidate.Title;
		existing.Company = company;
		if (candidate.SourceUrl != null)
		{
			existing.SourceUrl = candidate.SourceUrl.AbsoluteUri;
		}

		if (!string.IsNullOrWhiteSpace(candidate.Location))
		{
			existing.Location = candidate.Location;
		}

		existing.DateScraped = DateTime.UtcNow;
	}

	private static async Task<CandidateStatus> UpdateExistingAsync(
		JobsDbContext context,
		IJobRepository repository,
		Job existing,
		EmailJobCandidate candidate,
		string company,
		long sentOnUtcTicks)
	{
		long? savedTicks = await context.Database.SqlQuery<long?>(
			$"""
			SELECT "sentOnUtcTicks" AS "Value"
			FROM "JobEmailFreshness" WHERE "jobId" = {existing.Id}
			""").SingleOrDefaultAsync().ConfigureAwait(false);
		CandidateStatus outcome = CandidateStatus.Unchanged;

		if (savedTicks == null || sentOnUtcTicks > savedTicks.Value)
		{
			if (HasSummaryChanges(existing, candidate, company))
			{
				ApplySummary(existing, candidate, company);
				await repository.UpdateAsync(existing).ConfigureAwait(false);
				outcome = CandidateStatus.Updated;
			}

			await SaveEmailTimestampAsync(context, existing.Id, sentOnUtcTicks)
				.ConfigureAwait(false);
		}

		return outcome;
	}

	private static async Task SaveEmailTimestampAsync(
		JobsDbContext context, int jobId, long sentOnUtcTicks)
	{
		await context.Database.ExecuteSqlAsync(
			$"""
			INSERT INTO "JobEmailFreshness" ("jobId", "sentOnUtcTicks")
			VALUES ({jobId}, {sentOnUtcTicks})
			ON CONFLICT ("jobId") DO UPDATE
			SET "sentOnUtcTicks" = excluded."sentOnUtcTicks"
			""").ConfigureAwait(false);
	}

	private static EmailImportResult CreateResult(
		string sourceName,
		EmailParseResult parsed,
		List<CandidateStatus> outcomes)
	{
		EmailImportStatus status = EmailImportStatus.Completed;
		if (parsed.Status == EmailParseStatus.NeedsReview)
		{
			status = EmailImportStatus.NeedsReview;
		}

		List<string> messages = new List<string>(parsed.Messages);
		if (outcomes.Contains(CandidateStatus.NeedsReview))
		{
			status = EmailImportStatus.NeedsReview;
			messages.Add("Candidates without a company require review.");
		}

		bool hasEstimatedDates = parsed.Candidates.Any(
			candidate => candidate.IsPostingDateEstimated);
		if (hasEstimatedDates)
		{
			messages.Add("Posting dates are estimates from email timestamps.");
		}

		return Summarize(sourceName, status, outcomes, messages);
	}

	private static EmailImportResult Summarize(
		string sourceName,
		EmailImportStatus status,
		List<CandidateStatus> outcomes,
		List<string> messages)
	{
		return new EmailImportResult(
			sourceName,
			status,
			outcomes.Count(outcome => outcome == CandidateStatus.Added),
			outcomes.Count(outcome => outcome == CandidateStatus.Updated),
			outcomes.Count(outcome => outcome == CandidateStatus.Unchanged),
			string.Join("; ", messages));
	}

	private async Task<EmailImportResult> ImportEmailAsync(
		EmailReadResult source)
	{
		if (source.Status != EmailReadStatus.Read || source.Email == null)
		{
			return NoWrites(
				source.SourceName, EmailImportStatus.Failed, source.Message);
		}

		try
		{
			EmailParseResult parsed = await parser.ParseAsync(source.Email)
				.ConfigureAwait(false);

			if (parsed.Status == EmailParseStatus.Ignored)
			{
				return NoWrites(
					source.SourceName,
					EmailImportStatus.Ignored,
					string.Join("; ", parsed.Messages));
			}

			long sentOnUtcTicks = source.Email.SentOn.Ticks;
			return await SaveCandidatesAsync(
				source.SourceName, parsed, sentOnUtcTicks)
				.ConfigureAwait(false);
		}
		catch (Exception exception) when (
			exception is DbUpdateException or SqliteException or
				InvalidOperationException)
		{
			return NoWrites(
				source.SourceName, EmailImportStatus.Failed, exception.Message);
		}
	}

	private async Task<EmailImportResult> SaveCandidatesAsync(
		string sourceName, EmailParseResult parsed, long sentOnUtcTicks)
	{
		using JobsDbContext context = createContext();
		using IDbContextTransaction transaction =
			await context.Database.BeginTransactionAsync()
				.ConfigureAwait(false);
		JobRepository repository = new JobRepository(context);
		List<CandidateStatus> outcomes =
			await WriteCandidatesAsync(
				context, repository, parsed.Candidates, sentOnUtcTicks)
				.ConfigureAwait(false);
		await transaction.CommitAsync().ConfigureAwait(false);
		return CreateResult(sourceName, parsed, outcomes);
	}
}
