/////////////////////////////////////////////////////////////////////////////
// <copyright file="TokyoDevSalaryParser.cs" company="Digital Zen Works">
// Copyright c 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Scrapers;

using System;
using System.Globalization;
using System.Text.RegularExpressions;
using DigitalZenWorks.JobsDb.Library.Models;

/// <summary>
/// Extracts existing TokyoDev salary fields for both scraper transports.
/// </summary>
internal static partial class TokyoDevSalaryParser
{
	/// <summary>
	/// Applies a salary range and any recognized currency to a listing.
	/// </summary>
	/// <param name="salaryText">The text of the salary field.</param>
	/// <param name="job">The listing to update.</param>
	/// <param name="defaultToUsd">Whether to use USD when unspecified.</param>
	internal static void Apply(string salaryText, Job job, bool defaultToUsd)
	{
		MatchCollection numbers = SalaryAmounts().Matches(salaryText);
		if (numbers.Count >= 2)
		{
			if (TryReadAmount(numbers[0].Value, out decimal minimum))
			{
				job.SalaryMin = minimum;
			}

			if (TryReadAmount(numbers[1].Value, out decimal maximum))
			{
				job.SalaryMax = maximum;
			}
		}

		if (salaryText.Contains('\u00a5', StringComparison.Ordinal) ||
			salaryText.Contains("JPY", StringComparison.OrdinalIgnoreCase))
		{
			job.SalaryCurrency = "JPY";
		}
		else if (defaultToUsd ||
			salaryText.Contains('$', StringComparison.Ordinal) ||
			salaryText.Contains("USD", StringComparison.OrdinalIgnoreCase))
		{
			job.SalaryCurrency = "USD";
		}
	}

	[GeneratedRegex(@"[\d,]+")]
	private static partial Regex SalaryAmounts();

	private static bool TryReadAmount(string text, out decimal amount)
	{
		string digits = text.Replace(
			",", string.Empty, StringComparison.Ordinal);
		return decimal.TryParse(
			digits,
			NumberStyles.Number,
			CultureInfo.CurrentCulture,
			out amount);
	}
}
