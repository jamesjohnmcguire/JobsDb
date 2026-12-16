/////////////////////////////////////////////////////////////////////////////
// <copyright file="ExportedEmailReader.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Library.EmailImport;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Reads exported EML messages without modifying the input files.
/// </summary>
public static class ExportedEmailReader
{
	/// <summary>
	/// Reads the EML messages in the immediate directory.
	/// </summary>
	/// <param name="directoryPath">The export batch directory.</param>
	/// <returns>One read outcome per exported entry ID.</returns>
	public static IReadOnlyList<EmailReadResult> ReadDirectory(
		string directoryPath)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);

		string[] paths = Directory.GetFiles(directoryPath);
		Array.Sort(paths, StringComparer.Ordinal);

		IEnumerable<string> emailPaths = paths.Where(IsEml);
		IEnumerable<IGrouping<string, string>> exports =
			GroupExportsByEntryId(emailPaths);

		List<EmailReadResult> results = new List<EmailReadResult>();

		foreach (IGrouping<string, string> export in exports)
		{
			EmailReadResult result = ReadExport(export);
			results.Add(result);
		}

		return results;
	}

	/// <summary>
	/// Reads a single export or reports a duplicate entry ID.
	/// </summary>
	/// <param name="exports">The paths grouped by export entry ID.</param>
	/// <returns>The outcome for the entry ID.</returns>
	internal static EmailReadResult ReadExport(
		IGrouping<string, string> exports)
	{
		string entryId = exports.Key;
		int exportCount = exports.Count();
		EmailReadResult result;

		if (exportCount > 1)
		{
			result = new EmailReadResult(
				entryId,
				EmailReadStatus.Failed,
				null,
				"Duplicate EML exports.");
		}
		else
		{
			string path = exports.First();
			result = EmlEmailReader.Read(entryId, path);
		}

		return result;
	}

	private static IEnumerable<IGrouping<string, string>> GroupExportsByEntryId(
		IEnumerable<string> emailPaths)
	{
		IEnumerable<IGrouping<string, string>> groups = emailPaths.GroupBy(
			path => Path.GetFileNameWithoutExtension(path),
			StringComparer.OrdinalIgnoreCase);

		return groups.OrderBy(
			group => group.Key, StringComparer.OrdinalIgnoreCase);
	}

	private static bool IsEml(string path)
	{
		string extension = Path.GetExtension(path);
		return extension.Equals(".eml", StringComparison.OrdinalIgnoreCase);
	}
}
