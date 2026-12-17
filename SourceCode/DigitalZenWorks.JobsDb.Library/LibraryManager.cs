/////////////////////////////////////////////////////////////////////////////
// <copyright file="LibraryManager.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Configuration;
using DigitalZenWorks.JobsDb.Library.EmailImport;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using DigitalZenWorks.JobsDb.Library.Services;

/// <summary>
/// Initializes library services and coordinates operation lifetimes.
/// </summary>
public sealed class LibraryManager : IDisposable
{
	private readonly string databasePath;
	private readonly IJobQueryService jobQueries;
	private readonly IJobPriorityService jobPriorities;
	private readonly IJobApplicationService jobApplications;
	private readonly IJobArchiveService jobArchive;
	private readonly IEmailImportService emailImports;
	private readonly Lazy<IJobRefreshService> refreshService;
	private bool disposed;

	private LibraryManager(JobsDbContext context)
	{
		databasePath = Path.GetFullPath(context.GetDatabasePath());

		DatabaseJobReader jobReader =
			new DatabaseJobReader(CreateOperationContext);
		jobQueries = new JobQueryService(jobReader);
		jobPriorities = new DatabaseJobPriorityService(CreateOperationContext);
		jobApplications = new DatabaseJobApplicationService(
			CreateOperationContext);
		jobArchive = new DatabaseJobArchiveService(CreateOperationContext);
		emailImports = new EmailImportService(
			CreateOperationContext, CreateEmailJobParser());
		refreshService = new Lazy<IJobRefreshService>(CreateRefreshService);
	}

	/// <summary>
	/// Gets the service supplying job collections.
	/// </summary>
	public IJobQueryService JobQueries
	{
		get
		{
			ObjectDisposedException.ThrowIf(disposed, this);
			return jobQueries;
		}
	}

	/// <summary>Gets the service for saving job priorities.</summary>
	public IJobPriorityService JobPriorities
	{
		get
		{
			ObjectDisposedException.ThrowIf(disposed, this);
			return jobPriorities;
		}
	}

	/// <summary>Gets the service for recording applied marks.</summary>
	public IJobApplicationService JobApplications
	{
		get
		{
			ObjectDisposedException.ThrowIf(disposed, this);
			return jobApplications;
		}
	}

	/// <summary>Gets the service for archiving and restoring jobs.</summary>
	public IJobArchiveService JobArchive
	{
		get
		{
			ObjectDisposedException.ThrowIf(disposed, this);
			return jobArchive;
		}
	}

	/// <summary>Gets the exported-email import service.</summary>
	public IEmailImportService EmailImports
	{
		get
		{
			ObjectDisposedException.ThrowIf(disposed, this);
			return emailImports;
		}
	}

	/// <summary>
	/// Gets the refresh service, preparing acquisition only when requested.
	/// </summary>
	public IJobRefreshService Refresh
	{
		get
		{
			ObjectDisposedException.ThrowIf(disposed, this);
			return refreshService.Value;
		}
	}

	/// <summary>
	/// Checks whether a saved address leads to the expected job and an
	/// application link.
	/// </summary>
	/// <param name="job">The lead to check.</param>
	/// <param name="cancellationToken">Cancels the request.</param>
	/// <returns>The inspection outcome.</returns>
	public static Task<PostingInspection> InspectPostingAsync(
		Job job, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(job);

		Task<PostingInspection> inspection = PostingInspector.InspectAsync(
			job.SourceUrl, job.Title, job.Company, cancellationToken);
		return inspection;
	}

	/// <summary>
	/// Imports an email batch into the application database.
	/// </summary>
	/// <param name="directoryPath">The EML export directory.</param>
	/// <returns>The batch totals and individual message outcomes.</returns>
	public static Task<EmailImportBatchResult> ImportEmailsAsync(
		string directoryPath)
	{
		return ImportEmailsAsync(directoryPath, null);
	}

	/// <summary>
	/// Validates an existing database and prepares library services.
	/// </summary>
	/// <param name="databasePath">
	/// Database filename, or null to use the application database.
	/// </param>
	/// <returns>The initialized library manager.</returns>
	public static LibraryManager Initialize(string? databasePath = null)
	{
		JobsDbContext context;

		if (databasePath == null)
		{
			context = new JobsDbContext();
		}
		else
		{
			context = new JobsDbContext(databasePath);
		}

		using (context)
		{
			context.ValidateDatabase();
			return new LibraryManager(context);
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (disposed)
		{
			return;
		}

		disposed = true;
		GC.SuppressFinalize(this);
	}

	/// <summary>
	/// Imports an email batch using a supplied database path.
	/// </summary>
	/// <param name="directoryPath">The EML export directory.</param>
	/// <param name="databasePath">The database file or null.</param>
	/// <returns>The batch totals and individual message outcomes.</returns>
	internal static async Task<EmailImportBatchResult> ImportEmailsAsync(
		string directoryPath, string? databasePath)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);

		using LibraryManager library = Initialize(databasePath);

		return await library.EmailImports.ImportDirectoryAsync(directoryPath)
			.ConfigureAwait(false);
	}

	private static EmailJobParserRouter CreateEmailJobParser()
	{
		LinkedInEmailParser linkedInParser = new LinkedInEmailParser();
		LensaEmailParser lensaParser = new LensaEmailParser();
		Dictionary<string, IEmailJobParser> parsersBySender =
			new Dictionary<string, IEmailJobParser>
			{
				{ LinkedInEmailParser.JobAlertSender, linkedInParser },
				{ IndeedEmailParser.JobAlertSender, new IndeedEmailParser() },
				{ "jobalert@lensa.com", lensaParser },
				{ "lensa24@lensa.com", lensaParser },
				{ "jobalert=lensa.com@mg1.lensa.com", lensaParser },
				{ "jobalert=lensa.com@mg2.lensa.com", lensaParser },
				{ "jobalert=lensa.com@mg3.lensa.com", lensaParser },
				{ "lensa24=lensa.com@mg3.lensa.com", lensaParser },
				{
					DirectlyApplyEmailParser.JobAlertSender,
					new DirectlyApplyEmailParser()
				},
				{
					MicrosoftCareersEmailParser.JobAlertSender,
					new MicrosoftCareersEmailParser()
				},
				{ RemoguEmailParser.JobAlertSender, new RemoguEmailParser() },
				{
					StartupJobsEmailParser.JobAlertSender,
					new StartupJobsEmailParser()
				}
			};
		return new EmailJobParserRouter(parsersBySender);
	}

	private static IJobRefreshService CreateScraperService(
		JobsDbContext context)
	{
		IJobRepository jobRepository = new JobRepository(context);
		ICredentialRepository credentialRepository =
			new CredentialRepository(context);
		ConfigurationManager configurationManager =
			new ConfigurationManager();
		CookieManager cookieManager = new CookieManager();
		ScraperService service = new ScraperService(context);
		service.RegisterScraper(
			"LinkedIn",
			new LinkedInScraper(
				jobRepository,
				credentialRepository,
				cookieManager,
				configurationManager));
		service.RegisterScraper(
			"TokyoDev",
			new TokyoDevScraper(
				jobRepository, credentialRepository, useBrowser: true));
		return service;
	}

	private JobsDbContext CreateOperationContext()
	{
		ObjectDisposedException.ThrowIf(disposed, this);
		return new JobsDbContext(databasePath);
	}

	private IJobRefreshService CreateRefreshService()
	{
		return new JobRefreshService(
			CreateOperationContext, CreateScraperService);
	}
}
