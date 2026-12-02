/////////////////////////////////////////////////////////////////////////////
// <copyright file="RelativeDateParser.cs" company="Digital Zen Works">
// Copyright c 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Utilities;

using System;
using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>
/// Converts English relative date labels using a caller-supplied time.
/// </summary>
internal static partial class RelativeDateParser
{
	/// <summary>
	/// Parses a date label or returns the reference time when unavailable.
	/// </summary>
	/// <param name="text">The relative date label.</param>
	/// <param name="referenceTime">The time from which to subtract.</param>
	/// <returns>The inferred date or the reference time.</returns>
	internal static DateTime Parse(string? text, DateTime referenceTime)
	{
		if (string.IsNullOrWhiteSpace(text))
		{
			return referenceTime;
		}

		string label = text.Trim();
		if (label.Equals("yesterday", StringComparison.OrdinalIgnoreCase))
		{
			return Subtract(referenceTime, "day", 1);
		}

		Match match = RelativeDatePattern().Match(label);
		if (!match.Success ||
			!TryReadAmount(match.Groups["amount"], out int amount))
		{
			return referenceTime;
		}

		string unit = match.Groups["unit"].Value.ToLowerInvariant();
		return Subtract(referenceTime, unit, amount);
	}

	[GeneratedRegex(
		@"\A(?:(?:posted|reposted)\s+)?" +
		@"(?:(?<amount>[0-9]+)\+?\s+|(?:a|an|one)\s+)?" +
		@"(?<unit>minute|hour|day|week|month)s?(?:\s+ago)?\z",
		RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex RelativeDatePattern();

	private static DateTime Subtract(
		DateTime referenceTime, string unit, int amount)
	{
		try
		{
			return unit switch
			{
				"minute" => referenceTime.AddMinutes(-amount),
				"hour" => referenceTime.AddHours(-amount),
				"day" => referenceTime.AddDays(-amount),
				"week" => referenceTime.AddDays(-7d * amount),
				"month" => referenceTime.AddMonths(-amount),
				_ => referenceTime
			};
		}
		catch (ArgumentOutOfRangeException)
		{
			return referenceTime;
		}
	}

	private static bool TryReadAmount(Group amountGroup, out int amount)
	{
		if (!amountGroup.Success)
		{
			amount = 1;
			return true;
		}

		return int.TryParse(
			amountGroup.Value,
			NumberStyles.None,
			CultureInfo.InvariantCulture,
			out amount);
	}
}
