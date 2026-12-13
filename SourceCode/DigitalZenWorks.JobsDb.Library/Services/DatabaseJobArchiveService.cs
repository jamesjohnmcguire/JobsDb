/////////////////////////////////////////////////////////////////////////////
// <copyright file="DatabaseJobArchiveService.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Services;

using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Updates the archive state of a stored posting.
/// </summary>
internal sealed class DatabaseJobArchiveService : IJobArchiveService
{
	private readonly Func<JobsDbContext> createContext;

	/// <summary>
	/// Initializes a new instance of the
	/// <see cref="DatabaseJobArchiveService"/> class.
	/// </summary>
	/// <param name="createContext">Creates a context for each write.</param>
	internal DatabaseJobArchiveService(Func<JobsDbContext> createContext)
	{
		this.createContext = createContext;
	}

	/// <inheritdoc/>
	public async Task<bool> SetArchivedAsync(int jobId, bool archived)
	{
		using JobsDbContext context = createContext();
		int updated = await context.Jobs
			.Where(job => job.Id == jobId)
			.ExecuteUpdateAsync(change => change.SetProperty(
				job => job.IsArchived, archived)).ConfigureAwait(false);
		return updated != 0;
	}
}
