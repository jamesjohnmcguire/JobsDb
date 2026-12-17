/////////////////////////////////////////////////////////////////////////////
// <copyright file="MicrosoftCareersEmailParser.cs"
// company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Utilities;
using HtmlAgilityPack;

/// <summary>
/// Extracts posting summaries from Microsoft Careers recommendation emails.
/// </summary>
internal sealed class MicrosoftCareersEmailParser : IEmailJobParser
{
	/// <summary>Sender address for Microsoft Careers recommendations.</summary>
	internal const string JobAlertSender =
		"donotreply@email.careers.microsoft.com";

	private const string PostingPath = "/careerhub/explore/jobs/";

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
				["No supported Microsoft Careers alert body was found."]);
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

		IEnumerable<HtmlNode> links = document.DocumentNode.Descendants("a")
			.Where(link => HtmlText.Normalize(link.InnerText) == "Apply Now");
		foreach (HtmlNode link in links)
		{
			EmailJobCandidate? candidate = ReadCandidate(link, sentOn);
			if (candidate == null)
			{
				unreadCards++;
			}
			else if (identifiers.Add(candidate.SourceJobId))
			{
				candidates.Add(candidate);
			}
		}

		EmailParseResult result = CreateResult(candidates, unreadCards);
		return result;
	}

	private static EmailJobCandidate? ReadCandidate(
		HtmlNode link, DateTime sentOn)
	{
		string? identifier = ReadPostingIdentifier(link);
		HtmlNode? card = link.Ancestors("td")
			.FirstOrDefault(cell => cell.Elements("p").Any());
		HtmlNode? heading = card?.Elements("p").FirstOrDefault();
		EmailJobCandidate? candidate = null;

		if (identifier != null && card != null && heading != null)
		{
			string title = HtmlText.Normalize(heading.InnerText);
			if (title.Length > 0)
			{
				HtmlNode? locationTable = card.Elements("table").FirstOrDefault();
				HtmlNode? detail = locationTable?.Descendants("p").FirstOrDefault();
				string? location = null;
				if (detail != null)
				{
					location = HtmlText.Normalize(detail.InnerText);
				}

				Uri address = new Uri(
					"https://apply.careers.microsoft.com" + PostingPath +
					identifier + "?domain=microsoft.com");
				candidate = new EmailJobCandidate(
					"Microsoft Careers",
					identifier,
					address,
					title,
					"Microsoft",
					location,
					sentOn,
					true);
			}
		}

		return candidate;
	}

	private static string? ReadPostingIdentifier(HtmlNode anchor)
	{
		string href = anchor.GetAttributeValue("href", string.Empty);
		string target = HtmlEntity.DeEntitize(href);
		string? identifier = null;

		if (Uri.TryCreate(target, UriKind.Absolute, out Uri? tracker) &&
			EmailTrackingLinks.IsHttpsLink(tracker, "microsoft.eightfold.ai") &&
			tracker.AbsolutePath == "/vsimp")
		{
			string[]? destinations = HttpUtility.ParseQueryString(tracker.Query)
				.GetValues("n");
			if (destinations is { Length: 1 } &&
				Uri.TryCreate(destinations[0], UriKind.Absolute, out Uri? address) &&
				EmailTrackingLinks.IsHttpsLink(
					address, "apply.careers.microsoft.com"))
			{
				identifier = ReadIdentifierFromPath(address.AbsolutePath);
			}
		}

		return identifier;
	}

	private static string? ReadIdentifierFromPath(string path)
	{
		string? identifier = null;
		string trimmed = path.TrimEnd('/');
		if (trimmed.Length > PostingPath.Length &&
			trimmed.StartsWith(PostingPath, StringComparison.Ordinal))
		{
			string suffix = trimmed[PostingPath.Length..];
			if (suffix.All(char.IsAsciiDigit))
			{
				identifier = suffix;
			}
		}

		return identifier;
	}

	private static EmailParseResult CreateResult(
		List<EmailJobCandidate> candidates, int unreadCards)
	{
		EmailParseStatus status = EmailParseStatus.Parsed;
		IReadOnlyList<string> messages = [];
		if (unreadCards > 0)
		{
			status = EmailParseStatus.NeedsReview;
			messages = [$"Could not read {unreadCards} Microsoft Careers cards."];
		}
		else if (candidates.Count == 0)
		{
			status = EmailParseStatus.Ignored;
			messages = ["No Microsoft Careers posting cards were found."];
		}

		bool isAggregate = status != EmailParseStatus.Ignored;
		EmailParseResult result =
			new EmailParseResult(status, isAggregate, candidates, messages);
		return result;
	}
}
