/////////////////////////////////////////////////////////////////////////////
// <copyright file="RelativeDateParserTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System;
using DigitalZenWorks.JobsDb.Library.Utilities;
using NUnit.Framework;

/// <summary>
/// Verifies relative date labels against a fixed reference time.
/// </summary>
[TestFixture]
internal sealed class RelativeDateParserTests
{
	private static readonly DateTime ReferenceTime = new DateTime(
		2024, 3, 31, 12, 0, 0, DateTimeKind.Utc);

	/// <summary>
	/// Checks minute, hour, day, and week offsets.
	/// </summary>
	/// <param name="label">The date label to parse.</param>
	/// <param name="minutes">The expected age in minutes.</param>
	[TestCase("5 minutes ago", 5)]
	[TestCase("  Reposted 2 HOURS ago  ", 120)]
	[TestCase("an hour ago", 60)]
	[TestCase("day", 1440)]
	[TestCase("Yesterday", 1440)]
	[TestCase("3 days ago", 4320)]
	[TestCase("30+ days ago", 43200)]
	[TestCase("2 weeks ago", 20160)]
	public void Parse_SubtractsRelativeTime(string label, int minutes)
	{
		DateTime date = RelativeDateParser.Parse(label, ReferenceTime);

		Assert.That(date, Is.EqualTo(ReferenceTime.AddMinutes(-minutes)));
		Assert.That(date.Kind, Is.EqualTo(DateTimeKind.Utc));
	}

	/// <summary>
	/// Checks that months use calendar boundaries.
	/// </summary>
	[Test]
	public void Parse_SubtractsCalendarMonths()
	{
		DateTime expected = new DateTime(
			2024, 2, 29, 12, 0, 0, DateTimeKind.Utc);

		DateTime date = RelativeDateParser.Parse("a month ago", ReferenceTime);

		Assert.That(date, Is.EqualTo(expected));
	}

	/// <summary>
	/// Checks that invalid or unrepresentable labels use the reference time.
	/// </summary>
	/// <param name="label">The unsupported label.</param>
	[TestCase(null)]
	[TestCase("")]
	[TestCase("Monday")]
	[TestCase("weekly digest")]
	[TestCase("2147483648 hours ago")]
	[TestCase("2147483647 weeks ago")]
	public void Parse_InvalidLabelUsesReferenceTime(string? label)
	{
		DateTime date = RelativeDateParser.Parse(label, ReferenceTime);

		Assert.That(date, Is.EqualTo(ReferenceTime));
	}
}
