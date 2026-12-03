/////////////////////////////////////////////////////////////////////////////
// <copyright file="JobRepository.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Repositories;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library.Models;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Reads and writes job listings in the JobsDb database.
/// </summary>
public class JobRepository : IJobRepository
{
	private readonly JobsDbContext context;

	/// <summary>
	/// Initializes a new instance of the <see cref="JobRepository"/> class.
	/// </summary>
	/// <param name="context">
	/// The database context supplied by the caller.
	/// </param>
	public JobRepository(JobsDbContext context)
	{
		this.context = context;
	}

	/// <inheritdoc/>
	public async Task<List<Job>> GetAllAsync()
	{
		return await context.Jobs
			.AsNoTracking()
			.OrderByDescending(job => job.DatePosted)
			.ThenByDescending(job => job.Id)
			.ToListAsync().ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<List<Job>> GetByStatusAsync(ApplicationStatus status)
	{
		return await context.Jobs
			.Where(j => j.Status == status && !j.IsArchived)
			.OrderByDescending(j => j.DatePosted)
			.ToListAsync().ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<List<Job>> GetActiveJobsAsync()
	{
		return await context.Jobs
			.AsNoTracking()
			.Where(job => !job.IsArchived)
			.OrderByDescending(job => job.DatePosted)
			.ThenByDescending(job => job.Id)
			.ToListAsync().ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<Job?> GetByIdAsync(int id)
	{
		return await context.Jobs.FindAsync(id).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<Job?> GetBySourceIdAsync(
		string source, string sourceJobId)
	{
		return await context.Jobs
			.FirstOrDefaultAsync(j => j.Source == source && j.SourceJobId == sourceJobId).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<Job> AddAsync(Job job)
	{
		ArgumentNullException.ThrowIfNull(job);

		job.DateScraped = DateTime.UtcNow;
		context.Jobs.Add(job);
		await context.SaveChangesAsync().ConfigureAwait(false);
		return job;
	}

	/// <inheritdoc/>
	public async Task<Job> UpdateAsync(Job job)
	{
		Job? trackedJob = context.Jobs.Local.FirstOrDefault(
			existingJob => existingJob.Id == job.Id);

		if (trackedJob == null)
		{
			context.Jobs.Update(job);
		}
		else
		{
			context.Entry(trackedJob).CurrentValues.SetValues(job);
		}

		await context.SaveChangesAsync().ConfigureAwait(false);
		return job;
	}

	/// <inheritdoc/>
	public async Task<bool> DeleteAsync(int id)
	{
		Job? job = await GetByIdAsync(id).ConfigureAwait(false);
		if (job == null)
		{
			return false;
		}

		context.Jobs.Remove(job);
		await context.SaveChangesAsync().ConfigureAwait(false);
		return true;
	}

	/// <inheritdoc/>
	public async Task<bool> ExistsAsync(string source, string sourceJobId)
	{
		return await context.Jobs
			.AnyAsync(j => j.Source == source && j.SourceJobId == sourceJobId).ConfigureAwait(false);
	}

	/// <inheritdoc/>
	public async Task<List<Job>> SearchAsync(string searchTerm)
	{
		if (string.IsNullOrWhiteSpace(searchTerm))
		{
			return await GetActiveJobsAsync().ConfigureAwait(false);
		}

		var term = searchTerm.ToLower(CultureInfo.InvariantCulture);

		List<Job> results = await context.Jobs
			.Where(j => !j.IsArchived &&
				(EF.Functions.Like(j.Title, $"%{term}%") ||
				 EF.Functions.Like(j.Company, $"%{term}%") ||
				 EF.Functions.Like(j.Description, $"%{term}%") ||
				 EF.Functions.Like(j.Location, $"%{term}%")))
			.OrderByDescending(j => j.DatePosted)
			.ToListAsync().ConfigureAwait(false);

		return results;
	}
}
