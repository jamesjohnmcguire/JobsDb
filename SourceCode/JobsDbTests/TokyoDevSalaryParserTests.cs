/////////////////////////////////////////////////////////////////////////////
// <copyright file="TokyoDevSalaryParserTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Scrapers;
using NUnit.Framework;

/// <summary>
/// Covers salary ranges shared by the TokyoDev scraper transports.
/// </summary>
[TestFixture]
internal sealed class TokyoDevSalaryParserTests
{
	/// <summary>
	/// Reads a full numeric range and preserves each transport's default.
	/// </summary>
	/// <param name="salaryText">The salary field as shown on a posting.</param>
	/// <param name="defaultToUsd">Whether to default to USD.</param>
	/// <param name="currency">The expected currency.</param>
	[TestCase("\u00a550,000 - \u00a580,000", true, "JPY")]
	[TestCase("50,000 - 80,000 jpy", false, "JPY")]
	[TestCase("$50,000 - $80,000", false, "USD")]
	[TestCase("50,000 - 80,000 uSd", false, "USD")]
	[TestCase("50,000 - 80,000", true, "USD")]
	[TestCase("50,000 - 80,000", false, null)]
	public void Apply_ReadsRangeAndCurrency(
		string salaryText, bool defaultToUsd, string? currency)
	{
		Job job = new Job();

		TokyoDevSalaryParser.Apply(salaryText, job, defaultToUsd);

		Assert.That(job.SalaryMin, Is.EqualTo(50_000m));
		Assert.That(job.SalaryMax, Is.EqualTo(80_000m));
		Assert.That(job.SalaryCurrency, Is.EqualTo(currency));
	}
}
