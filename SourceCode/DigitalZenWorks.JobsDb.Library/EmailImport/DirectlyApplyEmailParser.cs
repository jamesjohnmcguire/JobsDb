/////////////////////////////////////////////////////////////////////////////
// <copyright file="DirectlyApplyEmailParser.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Utilities;
using HtmlAgilityPack;

/// <summary>
/// Extracts posting summaries from DirectlyApply match alerts.
/// </summary>
internal sealed class DirectlyApplyEmailParser : IEmailJobParser
{
	/// <summary>Sender address for DirectlyApply alerts.</summary>
	internal const string JobAlertSender = "team@directlyapply.com";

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
				["No supported DirectlyApply alert body was found."]);
		}

		return result;
	}

	private static EmailParseResult ParseCards(string html, DateTime sentOn)
	{
		HtmlDocument document = new HtmlDocument();
		document.LoadHtml(html);
		List<EmailJobCandidate> candidates = [];
		HashSet<string> identifiers =
			new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		int unreadCards = 0;
		IEnumerable<HtmlNode> headings = document.DocumentNode.Descendants("p")
			.Where(paragraph => paragraph.HasClass("job-title"));

		foreach (HtmlNode heading in headings)
		{
			EmailJobCandidate? candidate = ReadCandidate(heading, sentOn);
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
		HtmlNode heading, DateTime sentOn)
	{
		HtmlNode? link = heading.Elements("a").FirstOrDefault();
		HtmlNode? details = heading.ParentNode?.Elements("p")
			.SkipWhile(paragraph => paragraph != heading)
			.Skip(1).FirstOrDefault();
		EmailJobCandidate? candidate = null;

		if (link != null && details != null)
		{
			Uri? destination = ReadTrackingDestination(link);
			string? identifier = ReadPostingIdentifier(destination);
			string title = HtmlText.Normalize(link.InnerText);
			string detailText = HtmlText.Normalize(details.InnerText);
			string[] fields = detailText.Split(
				'\u2022', 2, StringSplitOptions.TrimEntries);

			if (identifier != null && title.Length > 0 && fields[0].Length > 0)
			{
				string? location = fields.Length == 2 ? fields[1] : null;
				Uri address = new Uri(
					"https://directlyapply.com/job/" + identifier);
				candidate = new EmailJobCandidate(
					"DirectlyApply",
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

	private static Uri? ReadTrackingDestination(HtmlNode link)
	{
		string href = link.GetAttributeValue("href", string.Empty);
		string target = HtmlEntity.DeEntitize(href);
		Uri? destination = null;

		if (Uri.TryCreate(target, UriKind.Absolute, out Uri? address) &&
			EmailTrackingLinks.IsHttpsLink(address, "tr.directlyapply.com") &&
			address.AbsolutePath.StartsWith("/t/c/", StringComparison.Ordinal))
		{
			string[]? tokens = HttpUtility.ParseQueryString(address.Query)
				.GetValues("u");
			if (tokens is { Length: 1 })
			{
				destination = DecodeDestination(tokens[0]);
			}
		}

		return destination;
	}

	private static Uri? DecodeDestination(string token)
	{
		Uri? destination = null;
		try
		{
			byte[] decoded = Base64Url.DecodeFromChars(token);
			string target = Encoding.UTF8.GetString(decoded);
			Uri.TryCreate(target, UriKind.Absolute, out destination);
		}
		catch (FormatException)
		{
			// The caller reports the posting card as unreadable.
		}

		return destination;
	}

	private static string? ReadPostingIdentifier(Uri? destination)
	{
		const string PostingPath = "/job/";
		string? identifier = null;
		if (destination != null)
		{
			string path = destination.AbsolutePath.TrimEnd('/');
			string candidate = string.Empty;

			if (EmailTrackingLinks.IsHttpsLink(
					destination, "directlyapply.com") &&
				path.StartsWith(PostingPath, StringComparison.Ordinal))
			{
				candidate = path[PostingPath.Length..];
			}
			else if (EmailTrackingLinks.IsHttpsLink(
				destination, "apply.directlyapply.com") && path.Length > 1)
			{
				candidate = path[1..];
			}

			if (candidate.Length == 24 && candidate.All(Uri.IsHexDigit))
			{
				byte[] bytes = Convert.FromHexString(candidate);
				identifier = Convert.ToHexStringLower(bytes);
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
			messages = [$"Could not read {unreadCards} DirectlyApply cards."];
		}
		else if (candidates.Count == 0)
		{
			status = EmailParseStatus.Ignored;
			messages = ["No DirectlyApply posting cards were found."];
		}

		bool isAggregate = status != EmailParseStatus.Ignored;
		EmailParseResult result =
			new EmailParseResult(status, isAggregate, candidates, messages);
		return result;
	}
}
