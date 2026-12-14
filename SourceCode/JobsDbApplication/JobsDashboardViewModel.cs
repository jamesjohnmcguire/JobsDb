/////////////////////////////////////////////////////////////////////////////
// <copyright file="JobsDashboardViewModel.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Application;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using DigitalZenWorks.JobsDb.Library;
using DigitalZenWorks.JobsDb.Library.EmailImport;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Services;

/// <summary>
/// Holds the job collection and its presentation state.
/// </summary>
internal sealed class JobsDashboardViewModel : INotifyPropertyChanged
{
	private const int InboxTab = 0;
	private const int ReviewedHighTab = 1;
	private const int ReviewedMediumTab = 2;
	private const int ReviewedLowTab = 3;
	private const int UnrankedTab = 4;
	private const int HiddenTab = 5;

	private readonly IJobQueryService jobQueries;
	private readonly Action<Uri> openPosting;
	private readonly IJobPriorityService? jobPriorities;
	private readonly IJobApplicationService? jobApplications;
	private readonly IJobArchiveService? jobArchive;
	private IReadOnlyList<Job> jobs = Array.Empty<Job>();
	private List<Job> visibleJobs = new List<Job>();
	private int selectedReviewTab;
	private Job? selectedJob;
	private string statusMessage = "Ready";
	private bool isLoading;
	private bool isSavingReview;

	/// <summary>
	/// Initializes a new instance of the <see cref="JobsDashboardViewModel"/>
	/// class.
	/// </summary>
	/// <param name="jobQueries">The service supplying stored listings.</param>
	/// <param name="openPosting">
	/// The browser action, or null to use the default launcher.
	/// </param>
	/// <param name="jobPriorities">The optional priority write service.</param>
	/// <param name="jobApplications">The applied-mark service.</param>
	/// <param name="jobArchive">The hide and restore service.</param>
	public JobsDashboardViewModel(
		IJobQueryService jobQueries,
		Action<Uri>? openPosting = null,
		IJobPriorityService? jobPriorities = null,
		IJobApplicationService? jobApplications = null,
		IJobArchiveService? jobArchive = null)
	{
		ArgumentNullException.ThrowIfNull(jobQueries);

		this.jobQueries = jobQueries;
		this.openPosting = openPosting ?? PostingLauncher.Open;
		this.jobPriorities = jobPriorities;
		this.jobApplications = jobApplications;
		this.jobArchive = jobArchive;
	}

	/// <inheritdoc/>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// Gets the listings available across the dashboard tabs.
	/// </summary>
	public IReadOnlyList<Job> Jobs
	{
		get
		{
			return jobs;
		}
	}

	/// <summary>
	/// Gets the listings in the selected review tab.
	/// </summary>
	public IReadOnlyList<Job> VisibleJobs
	{
		get
		{
			return visibleJobs;
		}
	}

	/// <summary>
	/// Gets or sets the selected tab index. Inbox is first.
	/// </summary>
	public int SelectedReviewTab
	{
		get
		{
			return selectedReviewTab;
		}

		set
		{
			if (selectedReviewTab == value ||
				value is < InboxTab or > HiddenTab)
			{
				return;
			}

			selectedReviewTab = value;

			OnPropertyChanged();
			NotifyOperationAvailability();
			OnPropertyChanged(nameof(ArchiveColumnHeader));
			ApplyReviewFilter(null);
			UpdateLoadedStatus();
		}
	}

	/// <summary>
	/// Gets or sets the listing selected in the dashboard.
	/// </summary>
	public Job? SelectedJob
	{
		get
		{
			return selectedJob;
		}

		set
		{
			selectedJob = value;

			OnPropertyChanged();
			OnPropertyChanged(nameof(SelectedPriority));
			OnPropertyChanged(nameof(SelectedApplicationStatus));
			OnPropertyChanged(nameof(CanOpenPosting));
			OnPropertyChanged(nameof(SelectedDescription));
		}
	}

	/// <summary>
	/// Gets the application status of the selected posting.
	/// </summary>
	public ApplicationStatus? SelectedApplicationStatus
	{
		get
		{
			return SelectedJob?.Status;
		}
	}

	/// <summary>
	/// Gets the priority rating of the selected posting.
	/// </summary>
	public int? SelectedPriority
	{
		get
		{
			return SelectedJob?.Priority;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the selected posting can be opened.
	/// </summary>
	public bool CanOpenPosting
	{
		get
		{
			string? soureUrl = SelectedJob?.SourceUrl;
			Uri? address = PostingLauncher.GetWebAddress(soureUrl);
			return address != null;
		}
	}

	/// <summary>
	/// Gets the selected description or an appropriate placeholder.
	/// </summary>
	public string SelectedDescription
	{
		get
		{
			return GetSelectedDescription();
		}
	}

	/// <summary>
	/// Gets the latest status shown in the dashboard.
	/// </summary>
	public string StatusMessage
	{
		get
		{
			return statusMessage;
		}

		private set
		{
			statusMessage = value;
			OnPropertyChanged();
		}
	}

	/// <summary>
	/// Gets a value indicating whether jobs are loading or importing.
	/// </summary>
	public bool IsLoading
	{
		get
		{
			return isLoading;
		}

		private set
		{
			isLoading = value;
			OnPropertyChanged();
			NotifyOperationAvailability();
		}
	}

	/// <summary>
	/// Gets a value indicating whether the dashboard can reload jobs.
	/// </summary>
	public bool CanLoad
	{
		get
		{
			bool result = !isLoading && !isSavingReview;
			return result;
		}
	}

	/// <summary>
	/// Gets a value indicating whether priorities can be edited.
	/// </summary>
	public bool CanEditPriority
	{
		get
		{
			bool result = jobPriorities != null && CanLoad &&
				selectedReviewTab != HiddenTab;
			return result;
		}
	}

	/// <summary>
	/// Gets a value indicating whether the dashboard can edit applied marks.
	/// </summary>
	public bool CanEditApplied
	{
		get
		{
			bool result = jobApplications != null && CanLoad == true &&
				selectedReviewTab != HiddenTab;

			return result;
		}
	}

	/// <summary>
	/// Gets a value indicating whether postings can be hidden or restored.
	/// </summary>
	public bool CanEditArchive => jobArchive != null && CanLoad;

	/// <summary>
	/// Gets the row action for the selected tab.
	/// </summary>
	public string ArchiveColumnHeader
	{
		get
		{
			string result = selectedReviewTab == HiddenTab ? "Restore" : "Hide";
			return result;
		}
	}

	/// <summary>
	/// Reloads listings and updates the selection and status.
	/// </summary>
	/// <returns>
	/// A task that completes when the load succeeds or the failure is reported.
	/// </returns>
	public async Task LoadJobsAsync()
	{
		if (!CanLoad)
		{
			return;
		}

		IsLoading = true;
		StatusMessage = "Loading jobs...";

		try
		{
			await RefreshJobsAsync().ConfigureAwait(true);
			UpdateLoadedStatus();
		}
		catch (Exception exception) when
			(exception is DbException or
				InvalidOperationException)
		{
			StatusMessage = "Unable to load jobs: " + exception.Message;
		}
		finally
		{
			IsLoading = false;
		}
	}

	/// <summary>
	/// Imports email exports and refreshes the displayed listings.
	/// </summary>
	/// <param name="directoryPath">The selected export folder.</param>
	/// <returns>A task that completes after the outcome is displayed.</returns>
	public async Task ImportEmailsAsync(string directoryPath)
	{
		if (!CanLoad)
		{
			return;
		}

		IsLoading = true;
		StatusMessage = "Importing emails...";
		string summary = string.Empty;

		try
		{
			EmailImportBatchResult batch = await Task.Run(
				() => LibraryManager.ImportEmailsAsync(directoryPath))
				.ConfigureAwait(true);
			summary = "Import finished. " + batch.JobSummary +
				" " + batch.MessageSummary;
			await RefreshJobsAsync().ConfigureAwait(true);
			StatusMessage = summary;
		}
		catch (Exception exception) when
			(exception is ArgumentException or
				DbException or
				InvalidOperationException or
				IOException or
				UnauthorizedAccessException)
		{
			if (summary.Length == 0)
			{
				StatusMessage = "Unable to import emails: " + exception.Message;
			}
			else
			{
				StatusMessage = summary + " Unable to reload jobs: " +
					exception.Message;
			}
		}
		finally
		{
			IsLoading = false;
		}
	}

	/// <summary>
	/// Opens the selected posting and reports the outcome in the status line.
	/// </summary>
	public void OpenSelectedPosting()
	{
		Uri? address = PostingLauncher.GetWebAddress(SelectedJob?.SourceUrl);

		if (address == null)
		{
			StatusMessage = "Select a job with a valid HTTP or HTTPS posting.";
			return;
		}

		OpenPosting(address);
	}

	/// <summary>
	/// Opens a validated web address in the default browser.
	/// </summary>
	/// <param name="address">The selected web link.</param>
	public void OpenPosting(Uri address)
	{
		try
		{
			openPosting(address);
			StatusMessage = "Opening posting link.";
		}
		catch (Exception exception) when (
			exception is Win32Exception or InvalidOperationException)
		{
			StatusMessage = "Unable to open posting: " + exception.Message;
		}
	}

	/// <summary>
	/// Saves a priority for the specified posting and updates the display.
	/// </summary>
	/// <param name="job">The posting whose button was clicked.</param>
	/// <param name="priority">The requested priority.</param>
	/// <param name="nextJobId">The adjacent grid row, if available.</param>
	/// <returns>A task that completes when the update is reported.</returns>
	public async Task SetPriorityAsync(
		Job job, JobPriority priority, int? nextJobId)
	{
		if (jobPriorities == null || !CanLoad || !jobs.Contains(job) ||
			job.IsArchived)
		{
			return;
		}

		isSavingReview = true;
		NotifyOperationAvailability();

		try
		{
			bool saved = await jobPriorities.SetPriorityAsync(job.Id, priority)
				.ConfigureAwait(true);

			if (!saved)
			{
				StatusMessage =
					"This posting is no longer available. Reload jobs.";
				return;
			}

			ApplySavedPriority(job, priority, nextJobId);
		}
		catch (Exception exception) when
			(exception is DbException or
				InvalidOperationException)
		{
			StatusMessage = "Unable to save priority: " + exception.Message;
		}
		finally
		{
			isSavingReview = false;
			NotifyOperationAvailability();
		}
	}

	/// <summary>
	/// Toggles the basic applied mark for a displayed job.
	/// </summary>
	/// <param name="job">The posting to update.</param>
	/// <param name="nextJobId">The adjacent row, when available.</param>
	/// <param name="confirmClearApplied">
	/// The confirmation action before clearing an applied mark.
	/// </param>
	/// <returns>A task that completes after the outcome is reported.</returns>
	public async Task ToggleAppliedAsync(
		Job job, int? nextJobId, Func<bool> confirmClearApplied)
	{
		if (jobApplications == null || !CanLoad || !jobs.Contains(job) ||
			job.IsArchived ||
			job.Status is not (ApplicationStatus.NotApplied or
				ApplicationStatus.Applied))
		{
			return;
		}

		bool applied = job.Status == ApplicationStatus.NotApplied;
		if (!applied && !confirmClearApplied())
		{
			return;
		}

		isSavingReview = true;
		NotifyOperationAvailability();

		try
		{
			bool saved = await jobApplications.SetAppliedAsync(job.Id, applied)
				.ConfigureAwait(true);
			if (saved)
			{
				ApplySavedApplication(job, applied, nextJobId);
			}
			else
			{
				StatusMessage = "Application status changed. Reload jobs.";
			}
		}
		catch (Exception exception) when
			(exception is DbException or
				InvalidOperationException)
		{
			StatusMessage = "Unable to save applied status: " +
				exception.Message;
		}
		finally
		{
			isSavingReview = false;
			NotifyOperationAvailability();
		}
	}

	/// <summary>
	/// Hides or restores the specified posting.
	/// </summary>
	/// <param name="job">The posting to update.</param>
	/// <param name="nextJobId">The adjacent row, when available.</param>
	/// <returns>A task that completes after the outcome is reported.</returns>
	public async Task ToggleArchivedAsync(Job job, int? nextJobId)
	{
		if (jobArchive == null || !CanLoad || !jobs.Contains(job))
		{
			return;
		}

		bool archived = !job.IsArchived;
		isSavingReview = true;
		NotifyOperationAvailability();

		try
		{
			bool saved = await jobArchive.SetArchivedAsync(job.Id, archived)
				.ConfigureAwait(true);

			if (saved)
			{
				ApplySavedArchive(job, archived, nextJobId);
			}
			else
			{
				StatusMessage = "Posting no longer exists. Reload jobs.";
			}
		}
		catch (Exception exception) when
			(exception is DbException or
				InvalidOperationException)
		{
			StatusMessage = "Unable to change posting visibility: " +
				exception.Message;
		}
		finally
		{
			isSavingReview = false;
			NotifyOperationAvailability();
		}
	}

	private static bool HasApplicationStatus(Job job)
	{
		return job.Status != ApplicationStatus.NotApplied;
	}

	private static int GetPostingTab(Job job)
	{
		if (job.IsArchived)
		{
			return HiddenTab;
		}

		return job.Priority switch
		{
			4 or 5 => ReviewedHighTab,
			3 => ReviewedMediumTab,
			1 or 2 => ReviewedLowTab,
			_ when job.Priority.HasValue || HasApplicationStatus(job) =>
				UnrankedTab,
			_ => InboxTab
		};
	}

	private static string GetTabTitle(int tab)
	{
		return tab switch
		{
			ReviewedHighTab => "Reviewed - A",
			ReviewedMediumTab => "Reviewed - B",
			ReviewedLowTab => "Reviewed - C",
			UnrankedTab => "Unranked",
			HiddenTab => "Hidden",
			_ => "Inbox"
		};
	}

	private void ApplyLoadedJobs(List<Job> loadedJobs)
	{
		int? selectedJobIdentifier = SelectedJob?.Id;
		jobs = loadedJobs;
		OnPropertyChanged(nameof(Jobs));
		ApplyReviewFilter(selectedJobIdentifier);
	}

	private void ApplySavedPriority(
		Job job, JobPriority priority, int? nextJobId)
	{
		int previousTab = GetPostingTab(job);
		job.Priority = (int)priority;
		int currentTab = GetPostingTab(job);
		RefreshPostingSelection(job, currentTab, nextJobId);
		StatusMessage = "Priority saved.";

		if (previousTab != currentTab)
		{
			string destination = GetTabTitle(currentTab);
			StatusMessage = $"Priority saved. Posting moved to {destination}.";
		}
	}

	private void ApplySavedApplication(Job job, bool applied, int? nextJobId)
	{
		job.Status = ApplicationStatus.NotApplied;
		StatusMessage = "Applied mark removed.";

		if (applied)
		{
			job.Status = ApplicationStatus.Applied;
			StatusMessage = "Marked as applied.";
		}

		int currentTab = GetPostingTab(job);
		RefreshPostingSelection(job, currentTab, nextJobId);
	}

	private void ApplySavedArchive(Job job, bool archived, int? nextJobId)
	{
		job.IsArchived = archived;
		int currentTab = GetPostingTab(job);

		RefreshPostingSelection(job, currentTab, nextJobId);
		StatusMessage = archived ? "Posting hidden." : "Posting restored.";
	}

	private void RefreshPostingSelection(Job job, int tab, int? nextJobId)
	{
		int rowIndex = visibleJobs.IndexOf(job);
		int? preferredJobId = SelectedJob?.Id;

		if (selectedReviewTab != tab && preferredJobId == job.Id)
		{
			preferredJobId = nextJobId;
		}

		int fallbackIndex = Math.Max(rowIndex, 0);
		ApplyReviewFilter(preferredJobId, fallbackIndex);
	}

	private void ApplyReviewFilter(int? preferredJobId, int fallbackIndex = 0)
	{
		visibleJobs = GetOrderedReviewJobs();
		Job? preferredJob = visibleJobs.Find(job => job.Id == preferredJobId);

		if (preferredJob == null && visibleJobs.Count > 0)
		{
			int index = Math.Min(fallbackIndex, visibleJobs.Count - 1);
			preferredJob = visibleJobs[index];
		}

		OnPropertyChanged(nameof(VisibleJobs));
		SelectedJob = preferredJob;
	}

	private void NotifyOperationAvailability()
	{
		OnPropertyChanged(nameof(CanLoad));
		OnPropertyChanged(nameof(CanEditPriority));
		OnPropertyChanged(nameof(CanEditApplied));
		OnPropertyChanged(nameof(CanEditArchive));
	}

	private List<Job> GetOrderedReviewJobs()
	{
		IEnumerable<Job> matchingJobs =
			jobs.Where(job => GetPostingTab(job) == selectedReviewTab);

		if (selectedReviewTab == InboxTab)
		{
			return matchingJobs.OrderBy(job => job.DatePosted)
				.ThenBy(job => job.Id)
				.ToList();
		}

		if (selectedReviewTab == HiddenTab)
		{
			return matchingJobs.OrderByDescending(job => job.DatePosted)
				.ThenByDescending(job => job.Id)
				.ToList();
		}

		return matchingJobs.OrderByDescending(HasApplicationStatus)
			.ThenByDescending(job => job.DatePosted)
			.ThenByDescending(job => job.Id)
			.ToList();
	}

	private void OnPropertyChanged(
		[CallerMemberName] string? propertyName = null)
	{
		PropertyChanged?.Invoke(
			this, new PropertyChangedEventArgs(propertyName));
	}

	private async Task RefreshJobsAsync()
	{
		List<Job> loadedJobs = await jobQueries.GetJobsAsync(
			includeArchived: true)
			.ConfigureAwait(true);
		ApplyLoadedJobs(loadedJobs);
	}

	private string GetSelectedDescription()
	{
		if (SelectedJob == null)
		{
			return "Select a job to review.";
		}

		if (string.IsNullOrWhiteSpace(SelectedJob.Description))
		{
			return "No description saved yet. Open the posting for details.";
		}

		return SelectedJob.Description;
	}

	private void UpdateLoadedStatus()
	{
		string tab = GetTabTitle(selectedReviewTab);
		string label = visibleJobs.Count == 1 ? "posting" : "postings";

		StatusMessage = $"{tab}: {visibleJobs.Count} {label}.";
	}
}
