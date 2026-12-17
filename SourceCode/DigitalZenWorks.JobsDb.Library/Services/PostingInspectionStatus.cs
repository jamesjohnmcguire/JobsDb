/////////////////////////////////////////////////////////////////////////////
// <copyright file="PostingInspectionStatus.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Services;

/// <summary>
/// Describes the outcome of checking a saved posting address.
/// </summary>
public enum PostingInspectionStatus
{
	/// <summary>The page requires manual review.</summary>
	NeedsReview,

	/// <summary>The server reports that the page is unavailable.</summary>
	Unavailable,

	/// <summary>The matching page contains an application link.</summary>
	MatchingPosting
}
