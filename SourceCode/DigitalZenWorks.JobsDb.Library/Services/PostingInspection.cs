/////////////////////////////////////////////////////////////////////////////
// <copyright file="PostingInspection.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Services;

using System;
using System.Net;

/// <summary>
/// Reports whether a saved address leads to the expected posting.
/// </summary>
/// <param name="Status">The outcome of the check.</param>
/// <param name="ApplicationUrl">The application link when found.</param>
/// <param name="ResponseStatusCode">The HTTP status when available.</param>
public sealed record PostingInspection(
	PostingInspectionStatus Status,
	Uri? ApplicationUrl = null,
	HttpStatusCode? ResponseStatusCode = null);
