/////////////////////////////////////////////////////////////////////////////
// <copyright file="TokyoDevPostingLinks.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.Scrapers;

using System;
using HtmlAgilityPack;

/// <summary>
/// Identifies TokyoDev postings by their company-qualified URL paths.
/// </summary>
internal static class TokyoDevPostingLinks
{
	private static readonly Uri Site = new Uri("https://www.tokyodev.com/");

	/// <summary>
	/// Finds a posting link when the node identifies exactly one posting.
	/// </summary>
	/// <param name="node">A listing card or link.</param>
	/// <returns>The posting URL or null if ambiguous.</returns>
	internal static Uri? FindPosting(HtmlNode node)
	{
		Uri? posting = null;
		foreach (HtmlNode link in node.DescendantsAndSelf("a"))
		{
			string href = link.GetAttributeValue("href", string.Empty);
			Uri? candidate = GetPosting(href);
			if (candidate == null)
			{
				continue;
			}

			if (posting != null && posting != candidate)
			{
				return null;
			}

			posting = candidate;
		}

		return posting;
	}

	private static Uri? GetPosting(string href)
	{
		string decoded = HtmlEntity.DeEntitize(href);
		if (!Uri.TryCreate(Site, decoded, out Uri? address) ||
			address.Scheme != Uri.UriSchemeHttps || !address.IsDefaultPort ||
			address.UserInfo.Length != 0 ||
			(!address.Host.Equals(Site.Host, StringComparison.Ordinal) &&
				!address.Host.Equals("tokyodev.com", StringComparison.Ordinal)))
		{
			return null;
		}

		string path = address.AbsolutePath.TrimEnd('/');
		string[] parts = path.Split('/');
		if (parts.Length != 5 || parts[1] != "companies" ||
			parts[2].Length == 0 || parts[3] != "jobs" ||
			parts[4].Length == 0)
		{
			return null;
		}

		return new Uri(Site, path);
	}
}
