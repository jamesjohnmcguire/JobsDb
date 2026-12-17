/////////////////////////////////////////////////////////////////////////////
// <copyright file="RemoguEmailParser.cs" company="Digital Zen Works">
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
/// Extracts freelance posting summaries from Remogu digests.
/// </summary>
internal sealed class RemoguEmailParser : IEmailJobParser
{
	/// <summary>Sender address for Remogu digests.</summary>
	internal const string JobAlertSender = "remogu@lassic.co.jp";

	/// <inheritdoc/>
	public EmailParseResult Parse(Email email)
	{
		ArgumentNullException.ThrowIfNull(email);

		EmailParseResult result;
		if (email.SenderAddress.Equals(
				JobAlertSender, StringComparison.OrdinalIgnoreCase) &&
			!string.IsNullOrWhiteSpace(email.HtmlBody))
		{
			result = ParseDigest(email.HtmlBody, email.SentOn);
		}
		else
		{
			result = new EmailParseResult(
				EmailParseStatus.Ignored,
				false,
				[],
				["No supported Remogu digest body was found."]);
		}

		return result;
	}

	private static EmailParseResult ParseDigest(string html, DateTime sentOn)
	{
		HtmlDocument document = new HtmlDocument();
		document.LoadHtml(html);
		List<EmailJobCandidate> candidates = [];
		HashSet<string> identifiers =
			new HashSet<string>(StringComparer.Ordinal);
		int unreadLinks = 0;

		foreach (HtmlNode link in document.DocumentNode.Descendants("a"))
		{
			string? identifier = ReadPostingIdentifier(link);
			if (identifier != null)
			{
				string title = HtmlText.Normalize(link.InnerText);
				if (title.Length == 0)
				{
					unreadLinks++;
				}
				else if (identifiers.Add(identifier))
				{
					EmailJobCandidate candidate = CreateCandidate(
						identifier, title, sentOn);
					candidates.Add(candidate);
				}
			}
		}

		EmailParseResult result = CreateResult(candidates, unreadLinks);
		return result;
	}

	private static string? ReadPostingIdentifier(HtmlNode link)
	{
		Uri? destination = EmailTrackingLinks.ReadCl0Destination(
			link, "e.remogu.jp", "remogu.jp");
		const string PostingPath = "/job/";
		string? identifier = null;

		if (destination != null &&
			destination.AbsolutePath.StartsWith(
				PostingPath, StringComparison.Ordinal))
		{
			string path = destination.AbsolutePath.TrimEnd('/');
			if (path.Length > PostingPath.Length)
			{
				string jobId = path[PostingPath.Length..];
				if (jobId.All(char.IsAsciiDigit))
				{
					identifier = jobId;
				}
			}
		}

		return identifier;
	}

	private static EmailJobCandidate CreateCandidate(
		string identifier, string title, DateTime sentOn)
	{
		Uri address = new Uri("https://remogu.jp/job/" + identifier + "/");

		// The digest names the listing agency. Client details may come later.
		EmailJobCandidate candidate = new EmailJobCandidate(
			"Remogu",
			identifier,
			address,
			title,
			null,
			null,
			sentOn,
			true)
		{
			ListingAgency = "Remogu (agency)"
		};

		return candidate;
	}

	private static EmailParseResult CreateResult(
		List<EmailJobCandidate> candidates, int unreadLinks)
	{
		EmailParseStatus status = EmailParseStatus.Parsed;
		IReadOnlyList<string> messages = [];
		if (unreadLinks > 0)
		{
			status = EmailParseStatus.NeedsReview;
			messages = [$"Could not read {unreadLinks} Remogu posting titles."];
		}
		else if (candidates.Count == 0)
		{
			status = EmailParseStatus.Ignored;
			messages = ["No Remogu posting links were found."];
		}

		bool isAggregate = status != EmailParseStatus.Ignored;
		EmailParseResult result =
			new EmailParseResult(status, isAggregate, candidates, messages);
		return result;
	}
}
