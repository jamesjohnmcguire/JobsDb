/////////////////////////////////////////////////////////////////////////////
// <copyright file="BaseTestsSupport.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDbTests;

using System;
using System.IO;
using DigitalZenWorks.JobsDb.Library.Models;
using NUnit.Framework;

/// <summary>
/// Base test support class.
/// </summary>
internal abstract class BaseTestsSupport
{
	private readonly string testDatabasePath;

	/// <summary>
	/// Initializes a new instance of the <see cref="BaseTestsSupport"/> class.
	/// </summary>
	protected BaseTestsSupport()
	{
		string databaseFileName = $"test_db_{Guid.NewGuid()}.db";
		testDatabasePath = Path.Combine(Path.GetTempPath(), databaseFileName);
	}

	/// <summary>
	/// Gets the test database path.
	/// </summary>
	protected string TestDbPath
	{
		get
		{
			return testDatabasePath;
		}
	}

	/// <summary>
	/// One time tear down method.
	/// </summary>
	[OneTimeTearDown]
	public void BaseOneTimeTearDown()
	{
		if (File.Exists(TestDbPath))
		{
			File.Delete(TestDbPath);
		}
	}

	/// <summary>
	/// Creates a job for a test to modify or insert.
	/// </summary>
	/// <returns>A new test job.</returns>
	protected static Job CreateTestJob()
	{
		Job job = new Job
		{
			Title = "Test",
			Company = "Test Company",
			Description = "Test Description",
			JobType = "Full-time",
			Notes = "Test Notes",
			Location = "Remote",
			Requirements = "None",
			RemoteType = "Remote",
			SalaryCurrency = "USD",
			Source = "Test",
			SourceUrl = "https://test.com",
			SourceJobId = "123",
			DatePosted = DateTime.UtcNow
		};

		return job;
	}

	/// <summary>
	/// Copy a job object.
	/// </summary>
	/// <param name="job">The job to be copied.</param>
	/// <returns>The copied job.</returns>
	protected static Job CopyJob(Job job)
	{
		Job copyJob = new Job
		{
			Title = job.Title,
			Company = job.Company,
			Description = job.Description,
			JobType = job.JobType,
			Notes = job.Notes,
			Location = job.Location,
			Requirements = job.Requirements,
			RemoteType = job.RemoteType,
			SalaryCurrency = job.SalaryCurrency,
			Source = job.Source,
			SourceUrl = job.SourceUrl,
			SourceJobId = job.SourceJobId,
			DatePosted = job.DatePosted,
			DateScraped = job.DateScraped,
			DateApplied = job.DateApplied,
			Status = job.Status,
			Priority = job.Priority,
			IsArchived = job.IsArchived
		};

		return copyJob;
	}
}
