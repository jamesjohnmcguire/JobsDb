/////////////////////////////////////////////////////////////////////////////
// <copyright file="StartupJobsEmailParser.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using System.Collections.Generic;
using System.Linq;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Utilities;
using HtmlAgilityPack;

/// <summary>
/// Extracts posting summaries from Startup Jobs digests.
/// </summary>
internal sealed class StartupJobsEmailParser : IEmailJobParser
{
	/// <summary>Sender address for Startup Jobs alerts.</summary>
	internal const string JobAlertSender = "alerts@startup.jobs";

	/// <inheritdoc/>
	public EmailParseResult Parse(Email email)
	{
		ArgumentNullException.ThrowIfNull(email);

		EmailParseResult result;
		if (email.SenderAddress.Equals(
				JobAlertSender, StringComparison.OrdinalIgnoreCase) &&
			!string.IsNullOrWhiteSpace(email.HtmlBody))
		{
			result = ParseCards(email.HtmlBody, email.SentOn);
		}
		else
		{
			result = new EmailParseResult(
				EmailParseStatus.Ignored,
				false,
				[],
				["No supported Startup Jobs alert body was found."]);
		}

		return result;
	}

	private static EmailParseResult ParseCards(string html, DateTime sentOn)
	{
		HtmlDocument document = new HtmlDocument();
		document.LoadHtml(html);
		List<EmailJobCandidate> candidates = [];
		HashSet<string> identifiers =
			new HashSet<string>(StringComparer.Ordinal);
		int unreadCards = 0;

		foreach (HtmlNode cell in document.DocumentNode.Descendants("td"))
		{
			if (IsPostingCell(cell))
			{
				EmailJobCandidate? candidate = ReadCandidate(cell, sentOn);
				if (candidate == null)
				{
					unreadCards++;
				}
				else if (identifiers.Add(candidate.SourceJobId))
				{
					candidates.Add(candidate);
				}
			}
		}

		EmailParseResult result = CreateResult(candidates, unreadCards);
		return result;
	}

	private static bool IsPostingCell(HtmlNode cell)
	{
		bool hasApplyLink = cell.Elements("div")
			.SelectMany(container => container.Elements("a"))
			.Any(link => HtmlText.Normalize(link.InnerText) == "Apply");
		return hasApplyLink;
	}

	private static EmailJobCandidate? ReadCandidate(
		HtmlNode cell, DateTime sentOn)
	{
		HtmlNode[] links = cell.Elements("a").Take(2).ToArray();
		EmailJobCandidate? candidate = null;
		if (links.Length == 2)
		{
			string title = HtmlText.Normalize(links[0].InnerText);
			Uri? address = ReadPostingAddress(links[0]);
			string? identifier = ReadPostingIdentifier(address);
			string details = HtmlText.Normalize(links[1].InnerText);
			string[] fields = details.Split('\u2022', StringSplitOptions.TrimEntries);

			if (title.Length > 0 && address != null && identifier != null &&
				fields[0].Length > 0)
			{
				string? location = ReadLocation(fields);
				candidate = new EmailJobCandidate(
					"Startup Jobs",
					identifier,
					address,
					title,
					fields[0],
					location,
					sentOn,
					true);
			}
		}

		return candidate;
	}

	private static Uri? ReadPostingAddress(HtmlNode titleLink)
	{
		string href = titleLink.GetAttributeValue("href", string.Empty);
		string target = HtmlEntity.DeEntitize(href);
		Uri? address = null;

		if (Uri.TryCreate(target, UriKind.Absolute, out Uri? link) &&
			IsHttpsLink(link, "link.startup.jobs") &&
			link.AbsolutePath.StartsWith("/CL0/", StringComparison.Ordinal))
		{
			string[] segments = link.AbsolutePath.Split('/');
			string destination = Uri.UnescapeDataString(segments[2]);
			if (Uri.TryCreate(destination, UriKind.Absolute, out Uri? decoded) &&
				IsHttpsLink(decoded, "startup.jobs"))
			{
				string canonical = decoded.GetLeftPart(UriPartial.Path);
				address = new Uri(canonical.TrimEnd('/'));
			}
		}

		return address;
	}

	private static bool IsHttpsLink(Uri address, string host)
	{
		bool matches = address.Scheme == Uri.UriSchemeHttps &&
			address.IsDefaultPort && address.UserInfo.Length == 0 &&
			address.Host.Equals(host, StringComparison.OrdinalIgnoreCase);
		return matches;
	}

	private static string? ReadPostingIdentifier(Uri? address)
	{
		string? identifier = null;
		if (address != null)
		{
			string slug = address.AbsolutePath[1..];
			int separator = slug.LastIndexOf('-', StringComparison.Ordinal);
			if (separator > 0 && separator < slug.Length - 1 &&
				slug.All(character => char.IsAsciiLetterOrDigit(character) ||
					character == '-'))
			{
				string suffix = slug[(separator + 1)..];
				if (suffix.All(char.IsAsciiDigit))
				{
					identifier = suffix;
				}
			}
		}

		return identifier;
	}

	private static string? ReadLocation(string[] fields)
	{
		string? location = null;
		if (fields.Length > 1)
		{
			const string Separator = " \u2013 ";
			int start = fields[1].IndexOf(Separator, StringComparison.Ordinal);
			if (start >= 0)
			{
				location = fields[1][(start + Separator.Length)..];
			}
		}

		return location;
	}

	private static EmailParseResult CreateResult(
		List<EmailJobCandidate> candidates, int unreadCards)
	{
		EmailParseStatus status = EmailParseStatus.Parsed;
		IReadOnlyList<string> messages = [];
		if (unreadCards > 0)
		{
			status = EmailParseStatus.NeedsReview;
			messages = [$"Could not read {unreadCards} Startup Jobs cards."];
		}
		else if (candidates.Count == 0)
		{
			status = EmailParseStatus.Ignored;
			messages = ["No Startup Jobs posting cards were found."];
		}

		bool isAggregate = status != EmailParseStatus.Ignored;
		EmailParseResult result =
			new EmailParseResult(status, isAggregate, candidates, messages);
		return result;
	}
}
