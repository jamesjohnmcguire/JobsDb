/////////////////////////////////////////////////////////////////////////////
// <copyright file="IJobArchiveService.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Services;

using System.Threading.Tasks;

/// <summary>
/// Saves whether a posting is hidden from active job collections.
/// </summary>
public interface IJobArchiveService
{
	/// <summary>
	/// Archives or restores a posting without changing its review state.
	/// </summary>
	/// <param name="jobId">The stored job identifier.</param>
	/// <param name="archived">Whether to archive the posting.</param>
	/// <returns>True if the posting exists and the state was saved.</returns>
	Task<bool> SetArchivedAsync(int jobId, bool archived);
}
