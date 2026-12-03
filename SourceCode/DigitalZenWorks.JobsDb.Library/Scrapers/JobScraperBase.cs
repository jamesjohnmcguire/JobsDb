/////////////////////////////////////////////////////////////////////////////
// <copyright file="JobScraperBase.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Scrapers;

using System;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;

/// <summary>
/// Base class for all job scrapers providing common functionality.
/// </summary>
public abstract class JobScraperBase
{
	/// <summary>
	/// The repository used to look up source credentials.
	/// </summary>
	protected readonly ICredentialRepository CredentialRepositoryValue;

	/// <summary>
	/// The repository used to read and save listings.
	/// </summary>
	protected readonly IJobRepository JobRepositoryValue;

	/// <summary>
	/// The identifier associated with this source.
	/// </summary>
	protected readonly string SourceNameValue;

	/// <summary>
	/// Initializes a new instance of the <see cref="JobScraperBase"/> class.
	/// </summary>
	/// <param name="jobRepository">The repository for stored listings.</param>
	/// <param name="credentialRepository">
	/// The repository for stored source credentials.
	/// </param>
	/// <param name="sourceName">
	/// The identifier for the scraper's source.
	/// </param>
	protected JobScraperBase(
		IJobRepository jobRepository,
		ICredentialRepository credentialRepository,
		string sourceName)
	{
		this.JobRepositoryValue = jobRepository;
		this.CredentialRepositoryValue = credentialRepository;
		this.SourceNameValue = sourceName;
	}

	/// <summary>
	/// Gets the repository used to look up source credentials.
	/// </summary>
	public ICredentialRepository CredentialRepository
	{
		get { return CredentialRepositoryValue; }
	}

	/// <summary>
	/// Gets the repository used to read and save listings.
	/// </summary>
	public IJobRepository JobRepository
	{
		get { return JobRepositoryValue; }
	}

	/// <summary>
	/// Gets the identifier for the scraper's source.
	/// </summary>
	public string SourceName
	{
		get { return SourceNameValue; }
	}

	/// <summary>
	/// Retrieves job listings for this source. The base implementation returns
	/// an empty result.
	/// </summary>
	/// <param name="filter">Optional source-specific search criteria.</param>
	/// <returns>The acquisition outcome reported by the scraper.</returns>
	public virtual async Task<ScraperResult> ScrapeJobsAsync(
		SearchFilter? filter = null)
	{
		ScraperResult result = new ScraperResult();

		return result;
	}

	/// <summary>
	/// Login to the source if required. Must be implemented by derived classes.
	/// </summary>
	/// <param name="credential">The account information for the source.</param>
	/// <returns>
	/// True when sign-in succeeds or is unnecessary, otherwise false.
	/// </returns>
	protected abstract Task<bool> LoginAsync(ScraperCredential credential);

	/// <summary>
	/// Get credentials for this scraper's source from the database.
	/// </summary>
	/// <returns>
	/// The stored credential, or null when no credential exists.
	/// </returns>
	protected async Task<ScraperCredential?> GetCredentialsAsync()
	{
		ScraperCredential? credential =
			await CredentialRepositoryValue.GetBySourceAsync(SourceNameValue)
			.ConfigureAwait(false);

		return credential;
	}

	/// <summary>
	/// Add a new job or update an existing one based on SourceJobId.
	/// </summary>
	/// <param name="job">The source listing with the values to save.</param>
	/// <returns>The listing after the insert or update.</returns>
	protected async Task<Job> AddOrUpdateJobAsync(Job job)
	{
		ArgumentNullException.ThrowIfNull(job);

		Job? existing = await JobRepositoryValue.GetBySourceIdAsync(
			job.Source, job.SourceJobId).ConfigureAwait(false);

		if (existing != null)
		{
			// Update only if certain fields changed
			existing.Title = job.Title;
			existing.Company = job.Company;
			existing.Location = job.Location;
			existing.Description = job.Description;
			existing.Requirements = job.Requirements;
			existing.SalaryMin = job.SalaryMin;
			existing.SalaryMax = job.SalaryMax;
			existing.SalaryCurrency = job.SalaryCurrency;
			existing.JobType = job.JobType;
			existing.RemoteType = job.RemoteType;
			existing.DateScraped = DateTime.UtcNow;

			return await JobRepositoryValue.UpdateAsync(existing).ConfigureAwait(false);
		}
		else
		{
			job.Source = SourceNameValue;
			job.DateScraped = DateTime.UtcNow;
			job.Status = ApplicationStatus.NotApplied;
			return await JobRepositoryValue.AddAsync(job).ConfigureAwait(false);
		}
	}
}
