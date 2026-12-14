/////////////////////////////////////////////////////////////////////////////
// <copyright file="DashboardBindingTests.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace JobsDb.Application.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Threading;
using DigitalZenWorks.JobsDb.Application;
using DigitalZenWorks.JobsDb.Library;
using DigitalZenWorks.JobsDb.Library.Models;
using DigitalZenWorks.JobsDb.Library.Repositories;
using DigitalZenWorks.JobsDb.Library.Services;
using JobsDbTests;
using Moq;
using NUnit.Framework;

/// <summary>
/// Verifies dashboard bindings against persisted jobs and preferences.
/// </summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
internal sealed class DashboardBindingTests
{
	/// <summary>
	/// Checks job display, selection, links, and saved review controls.
	/// </summary>
	[Test]
	public void Dashboard_ShowsDatabaseJobsAndUpdatesSelection()
	{
		string databasePath = Path.Combine(
			Path.GetTempPath(), "JobsDb-dashboard-" + Guid.NewGuid() + ".db");
		DatabaseTestSchema.Create(databasePath);
		try
		{
			using LibraryManager manager =
				LibraryManager.Initialize(databasePath);
			Job firstJob = new Job
			{
				Title = "Software Developer",
				Company = "Example Company",
				Location = "Tokyo",
				Description = "See (https://example.com/team) for details. " +
					"More at https://example.com/about.",
				Source = "TestSource",
				SourceUrl = "https://example.com/jobs/1",
				SourceJobId = "1",
				DatePosted = new DateTime(
					2026, 11, 17, 0, 0, 0, DateTimeKind.Utc)
			};
			Job secondJob = new Job
			{
				Title = "Senior Solutions Architect: Enterprise Database " +
					"Modernization and Distributed Systems Architecture " +
					"for Customers Across Japan",
				Company = "Example Company",
				Description = "Work on data pipelines.",
				Source = "TestSource",
				SourceUrl = "https://example.com/jobs/2",
				SourceJobId = "2",
				DatePosted = firstJob.DatePosted.AddDays(1)
			};
			Job appliedJob = new Job
			{
				Title = "Applied Posting",
				Company = "Example Company",
				Source = "TestSource",
				SourceJobId = "3",
				SourceUrl = "https://example.com/jobs/3",
				DatePosted = secondJob.DatePosted.AddDays(-1),
				Status = ApplicationStatus.Interviewing
			};
			using JobsDbContext preparation = new JobsDbContext(databasePath);
			JobRepository repository = new JobRepository(preparation);
			repository.AddAsync(firstJob).GetAwaiter().GetResult();
			repository.AddAsync(secondJob).GetAwaiter().GetResult();
			repository.AddAsync(appliedJob).GetAwaiter().GetResult();
			List<Uri> opened = new List<Uri>();
			JobsDashboardViewModel viewModel =
				new JobsDashboardViewModel(
				manager.JobQueries,
				opened.Add,
				manager.JobPriorities,
				manager.JobApplications,
				manager.JobArchive);
			viewModel.LoadJobsAsync().GetAwaiter().GetResult();
			Queue<bool> clearResponses = new Queue<bool>();
			clearResponses.Enqueue(false);
			clearResponses.Enqueue(true);
			MainWindow window = new MainWindow(
				viewModel, confirmClearApplied: _ => clearResponses.Dequeue());
			try
			{
				FrameworkElement dashboard = (FrameworkElement)window.Content;
				Size size = new Size(1068, 580);
				dashboard.Measure(size);
				dashboard.Arrange(new Rect(size));
				dashboard.UpdateLayout();
				Dispatcher.CurrentDispatcher.Invoke(
					() => { }, DispatcherPriority.ApplicationIdle);

				Button import = (Button)window.FindName("ImportEmailsButton");
				Assert.That(import.Content, Is.EqualTo("Import Emails"));
				Assert.That(import.IsEnabled, Is.True);
				DataGrid grid = (DataGrid)window.FindName("JobsGrid");
				PostingPreview preview =
					(PostingPreview)window.FindName("PostingPreviewPane");
				RichTextBox description =
					(RichTextBox)preview.FindName("JobDescription");
				TextBlock postingTitle =
					(TextBlock)preview.FindName("PostingTitle");
				TextBlock status = (TextBlock)window.FindName("StatusText");
				Assert.That(grid.Items.Count, Is.EqualTo(2));
				Assert.That(grid.IsReadOnly, Is.True);
				Assert.That(
					ReadDescription(description),
					Is.EqualTo(firstJob.Description));
				Assert.That(postingTitle.Text, Is.EqualTo(firstJob.Title));
				Assert.That(status.Text, Is.EqualTo("Inbox: 2 postings."));
				TextBlock title =
					(TextBlock)grid.Columns[0].GetCellContent(grid.Items[0]);
				Assert.That(title.Text, Is.EqualTo(firstJob.Title));

				CheckLongTitleCell(grid, (Job)grid.Items[1]);
				CheckColumnAlignment(grid);
				CheckPostingLinks(preview, description, opened, firstJob);

				grid.SelectedItem = grid.Items[1];
				Dispatcher.CurrentDispatcher.Invoke(
					() => { }, DispatcherPriority.ApplicationIdle);
				Assert.That(
					viewModel.SelectedJob!.Id, Is.EqualTo(secondJob.Id));
				Assert.That(
					ReadDescription(description),
					Is.EqualTo(secondJob.Description));
				Assert.That(postingTitle.Text, Is.EqualTo(secondJob.Title));
				viewModel.LoadJobsAsync().GetAwaiter().GetResult();
				Dispatcher.CurrentDispatcher.Invoke(
					() => { }, DispatcherPriority.ApplicationIdle);
				Assert.That(
					viewModel.SelectedJob!.Id, Is.EqualTo(secondJob.Id));

				TabControl tabs = (TabControl)window.FindName("ReviewTabs");
				CheckPriorityButton(
					grid, manager, secondJob.Id, firstJob.Id);
				Assert.That(tabs.SelectedIndex, Is.Zero);
				Assert.That(grid.Items.Count, Is.EqualTo(1));
				Assert.That(viewModel.SelectedJob!.Id, Is.EqualTo(firstJob.Id));

				tabs.SelectedIndex = 4;
				dashboard.UpdateLayout();
				Assert.That(grid.Items, Has.Count.EqualTo(1));
				Assert.That(
					viewModel.SelectedJob!.Id, Is.EqualTo(appliedJob.Id));

				tabs.SelectedIndex = 2;
				dashboard.UpdateLayout();
				Assert.That(grid.Items, Has.Count.EqualTo(1));
				Assert.That(
					viewModel.SelectedJob!.Id, Is.EqualTo(secondJob.Id));
				Button reviewedPriority = FindPriorityButton(grid, 0);
				Assert.That(
					reviewedPriority.FontWeight, Is.EqualTo(FontWeights.Bold));
				Button previewPriority = (Button)preview.FindName(
					"PreviewMediumPriority");
				Assert.That(
					previewPriority.FontWeight, Is.EqualTo(FontWeights.Bold));
				Assert.That(
					((SolidColorBrush)previewPriority.Background).Color,
					Is.EqualTo(
						((SolidColorBrush)reviewedPriority.Background).Color));
				CheckLongTitleCell(grid, (Job)grid.Items[0]);
				SavePreview(dashboard);
				CheckAppliedToggle(grid, tabs, manager, firstJob.Id);
				Assert.That(clearResponses, Is.Empty);
				CheckHideAndRestore(grid, tabs, manager, firstJob.Id);
			}
			finally
			{
				window.Close();
			}
		}
		finally
		{
			using JobsDbContext cleanup = new JobsDbContext(databasePath);
			cleanup.Database.EnsureDeleted();
		}
	}

	/// <summary>
	/// Checks that the dashboard fits below its configured minimum size.
	/// </summary>
	[Test]
	public void Startup_SmallWorkArea_KeepsDashboardInsideDesktop()
	{
		JobsDashboardViewModel viewModel =
			new JobsDashboardViewModel(Mock.Of<IJobQueryService>());
		Rect workArea = new Rect(24, 40, 640, 460);
		MainWindow window = new MainWindow(
			viewModel, startupWorkArea: workArea);
		try
		{
			Assert.That(window.Left, Is.EqualTo(workArea.Left));
			Assert.That(window.Top, Is.EqualTo(workArea.Top));
			Assert.That(window.Width, Is.EqualTo(workArea.Width));
			Assert.That(window.Height, Is.EqualTo(workArea.Height));
			Assert.That(window.MinWidth, Is.LessThanOrEqualTo(window.Width));
			Assert.That(window.MinHeight, Is.LessThanOrEqualTo(window.Height));
		}
		finally
		{
			window.Close();
		}
	}

	/// <summary>
	/// Checks that the detached preview shares selection and posting actions.
	/// </summary>
	[Test]
	public void PopOutPreview_FollowsSelectionAndRestoresDockedPane()
	{
		Job firstJob = new Job { Id = 1, Title = "First posting" };
		Job secondJob = new Job { Id = 2, Title = "Second posting" };
		List<Job> jobs = new List<Job> { firstJob, secondJob };
		Mock<IJobQueryService> queries = new Mock<IJobQueryService>();
		queries.Setup(service => service.GetJobsAsync(true))
			.ReturnsAsync(jobs);
		Mock<IJobPriorityService> priorities = new Mock<IJobPriorityService>();
		priorities.Setup(service => service.SetPriorityAsync(
			secondJob.Id, JobPriority.High)).ReturnsAsync(true);
		priorities.Setup(service => service.SetPriorityAsync(
			secondJob.Id, JobPriority.Medium)).ReturnsAsync(true);
		Mock<IJobApplicationService> applications =
			new Mock<IJobApplicationService>();
		applications.Setup(service =>
			service.SetAppliedAsync(firstJob.Id, true))
			.ReturnsAsync(true);
		JobsDashboardViewModel viewModel = new JobsDashboardViewModel(
			queries.Object,
			jobPriorities: priorities.Object,
			jobApplications: applications.Object);
		List<Window> confirmationOwners = new List<Window>();
		MainWindow window = new MainWindow(
			viewModel,
			confirmClearApplied: owner =>
			{
				confirmationOwners.Add(owner);
				return false;
			});
		window.ShowActivated = false;
		window.ShowInTaskbar = false;
		try
		{
			window.Show();
			Dispatcher.CurrentDispatcher.Invoke(
				() => { }, DispatcherPriority.ApplicationIdle);

			PostingPreview docked = (PostingPreview)window.FindName(
				"PostingPreviewPane");
			Button dockedPriority =
				(Button)docked.FindName("PreviewHighPriority");
			RaiseDoubleClick(docked, dockedPriority);
			Assert.That(window.OwnedWindows.Count, Is.Zero);

			TextBlock dockedHeading =
				(TextBlock)docked.FindName("PostingTitle");
			RaiseDoubleClick(docked, dockedHeading);
			Assert.That(window.OwnedWindows.Count, Is.EqualTo(1));
			Window firstPreviewWindow = window.OwnedWindows[0];
			firstPreviewWindow.Close();
			Assert.That(docked.Visibility, Is.EqualTo(Visibility.Visible));

			DataGrid grid = (DataGrid)window.FindName("JobsGrid");
			DataGridRow row = (DataGridRow)grid.ItemContainerGenerator
				.ContainerFromItem(secondJob);
			RaiseDoubleClick(grid, row);
			Assert.That(window.OwnedWindows.Count, Is.EqualTo(1));
			Window detachedWindow = window.OwnedWindows[0];
			PostingPreview detached = (PostingPreview)detachedWindow.Content;
			Assert.That(docked.Visibility, Is.EqualTo(Visibility.Collapsed));
			Assert.That(viewModel.SelectedJob, Is.SameAs(secondJob));
			TextBlock heading = (TextBlock)detached.FindName("PostingTitle");
			Assert.That(heading.Text, Is.EqualTo(secondJob.Title));
			Assert.That(detached.FindName("ImportEmailsButton"), Is.Null);

			Button priority = (Button)detached.FindName("PreviewHighPriority");
			priority.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			priorities.Verify(
				service => service.SetPriorityAsync(
					secondJob.Id, JobPriority.High),
				Times.Once);
			Assert.That(heading.Text, Is.EqualTo(firstJob.Title));

			Button applied = (Button)detached.FindName("PreviewApplied");
			StackPanel appliedContent = (StackPanel)applied.Content;
			TextBlock appliedLabel = (TextBlock)appliedContent.Children[0];
			Assert.That(appliedLabel.Text, Is.EqualTo("Applied"));
			grid.UpdateLayout();
			CheckPreviewAppliedMark(detached, FindAppliedButton(grid, 0));
			applied.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			applications.Verify(
				service => service.SetAppliedAsync(firstJob.Id, true),
				Times.Once);
			Assert.That(priority.IsEnabled, Is.False);
			Assert.That(applied.IsEnabled, Is.False);
			Assert.That(confirmationOwners, Is.Empty);

			viewModel.SelectedReviewTab = 4;
			grid.SelectedItem = firstJob;
			grid.UpdateLayout();
			CheckPreviewAppliedMark(detached, FindAppliedButton(grid, 0));
			Assert.That(appliedLabel.Text, Is.EqualTo("Applied"));
			ClickPostingButton(applied);
			Assert.That(confirmationOwners.Count, Is.EqualTo(1));
			Assert.That(confirmationOwners[0], Is.SameAs(detachedWindow));
			Assert.That(firstJob.Status, Is.EqualTo(ApplicationStatus.Applied));

			viewModel.SelectedReviewTab = 1;
			grid.SelectedItem = secondJob;
			Assert.That(priority.FontWeight, Is.EqualTo(FontWeights.Bold));
			Button mediumPriority = (Button)detached.FindName(
				"PreviewMediumPriority");
			Assert.That(mediumPriority.FontWeight, Is.EqualTo(FontWeights.Normal));
			mediumPriority.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
			Assert.That(grid.Items, Is.Empty);
			Assert.That(viewModel.SelectedJob, Is.Null);

			viewModel.SelectedReviewTab = 2;
			Assert.That(viewModel.SelectedJob, Is.SameAs(secondJob));
			Assert.That(priority.FontWeight, Is.EqualTo(FontWeights.Normal));
			Assert.That(
				mediumPriority.FontWeight, Is.EqualTo(FontWeights.Bold));

			detachedWindow.Close();
			Assert.That(docked.Visibility, Is.EqualTo(Visibility.Visible));
			Assert.That(window.OwnedWindows.Count, Is.Zero);

			viewModel.SelectedReviewTab = 4;
			grid.SelectedItem = firstJob;
			Button dockedApplied = (Button)docked.FindName("PreviewApplied");
			ClickPostingButton(dockedApplied);
			Assert.That(confirmationOwners.Count, Is.EqualTo(2));
			Assert.That(confirmationOwners[1], Is.SameAs(window));
			Assert.That(firstJob.Status, Is.EqualTo(ApplicationStatus.Applied));
			applications.Verify(
				service => service.SetAppliedAsync(firstJob.Id, false),
				Times.Never);
		}
		finally
		{
			window.Close();
		}
	}

	/// <summary>
	/// Checks the default theme, live switching, and saved selection.
	/// </summary>
	[Test]
	public void Dashboard_ChangesThemeAndRestoresSavedChoice()
	{
		string preferencePath = Path.Combine(
			Path.GetTempPath(), "JobsDb-theme-" + Guid.NewGuid() + ".txt");
		IJobQueryService jobQueries = Mock.Of<IJobQueryService>();
		JobsDashboardViewModel viewModel = new JobsDashboardViewModel(
			jobQueries);

		try
		{
			CheckThemeSelection(viewModel, preferencePath);
			CheckSavedTheme(viewModel, preferencePath);
		}
		finally
		{
			File.Delete(preferencePath);
		}
	}

	private static void CheckThemeSelection(
		JobsDashboardViewModel viewModel, string preferencePath)
	{
		MainWindow window = new MainWindow(viewModel, preferencePath);
		try
		{
			ComboBox selector = (ComboBox)window.FindName("ThemeSelector");
			Assert.That(selector.SelectedValue, Is.EqualTo("Dark"));
			Assert.That(File.Exists(preferencePath), Is.False);
			Color dark = ReadDashboardBackground(window);
			CheckTabTextContrast(window, dark, darkTheme: true);

			selector.SelectedValue = "System";
			Assert.That(File.ReadAllText(preferencePath), Is.EqualTo("System"));

			selector.SelectedValue = "Light";
			Assert.That(File.ReadAllText(preferencePath), Is.EqualTo("Light"));
			Color light = ReadDashboardBackground(window);

			Assert.That(light.R, Is.GreaterThan(dark.R));
			CheckTabTextContrast(window, light, darkTheme: false);
		}
		finally
		{
			window.Close();
		}
	}

	private static void CheckTabTextContrast(
		MainWindow window, Color background, bool darkTheme)
	{
		TabControl tabs = (TabControl)window.FindName("ReviewTabs");
		Size size = new Size(600, 60);
		tabs.Measure(size);
		tabs.Arrange(new Rect(size));
		foreach (TabItem tab in tabs.Items)
		{
			tab.ApplyTemplate();
			ContentPresenter header = (ContentPresenter)tab.Template.FindName(
				"TabHeader", tab);
			SolidColorBrush foreground =
				(SolidColorBrush)TextElement.GetForeground(header);
			int difference = darkTheme
				? foreground.Color.R - background.R
				: background.R - foreground.Color.R;
			Assert.That(difference, Is.GreaterThan(100));
		}
	}

	private static void CheckSavedTheme(
		JobsDashboardViewModel viewModel, string preferencePath)
	{
		MainWindow window = new MainWindow(viewModel, preferencePath);
		try
		{
			ComboBox selector = (ComboBox)window.FindName("ThemeSelector");
			Assert.That(selector.SelectedValue, Is.EqualTo("Light"));
		}
		finally
		{
			window.Close();
		}
	}

	private static void RaiseDoubleClick(
		Control control, DependencyObject source)
	{
		MouseButtonEventArgs arguments = new MouseButtonEventArgs(
			Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left);
		arguments.RoutedEvent = Control.MouseDoubleClickEvent;
		arguments.Source = source;
		control.RaiseEvent(arguments);
	}

	private static Color ReadDashboardBackground(MainWindow window)
	{
		DockPanel dashboard = (DockPanel)window.Content;
		window.ApplyTemplate();
		dashboard.UpdateLayout();
		SolidColorBrush background = (SolidColorBrush)dashboard.Background;
		return background.Color;
	}

	private static string ReadDescription(RichTextBox description)
	{
		TextRange text = new TextRange(
			description.Document.ContentStart, description.Document.ContentEnd);
		return text.Text.TrimEnd('\r', '\n');
	}

	private static void CheckPostingLinks(
		PostingPreview preview,
		RichTextBox description,
		List<Uri> opened,
		Job job)
	{
		Hyperlink source = (Hyperlink)preview.FindName("PostingAddressLink");
		Assert.That(source.IsEnabled, Is.True);
		source.RaiseEvent(new RoutedEventArgs(Hyperlink.ClickEvent));
		Assert.That(opened, Has.Count.EqualTo(1));
		Assert.That(opened[0].AbsoluteUri, Is.EqualTo(job.SourceUrl));

		Assert.That(description.IsDocumentEnabled, Is.True);
		Paragraph paragraph =
			(Paragraph)description.Document.Blocks.FirstBlock;
		Inline? candidate = paragraph.Inlines.FirstInline?.NextInline;
		Assert.That(candidate, Is.TypeOf<Hyperlink>());
		Hyperlink link = (Hyperlink)candidate!;
		Assert.That(
			link.NavigateUri.AbsoluteUri,
			Is.EqualTo("https://example.com/team"));
		Inline? finalContent = paragraph.Inlines.LastInline?.PreviousInline;
		Assert.That(finalContent, Is.TypeOf<Hyperlink>());
		Hyperlink lastLink = (Hyperlink)finalContent!;
		Assert.That(
			lastLink.NavigateUri.AbsoluteUri,
			Is.EqualTo("https://example.com/about"));
		RequestNavigateEventArgs request = new RequestNavigateEventArgs(
			link.NavigateUri, string.Empty);
		request.RoutedEvent = Hyperlink.RequestNavigateEvent;
		link.RaiseEvent(request);
		Assert.That(request.Handled, Is.True);
		Assert.That(opened, Has.Count.EqualTo(2));
		Assert.That(opened[1], Is.EqualTo(link.NavigateUri));
	}

	private static void CheckLongTitleCell(DataGrid grid, Job job)
	{
		TextBlock title = (TextBlock)grid.Columns[0].GetCellContent(job);
		FrameworkElement company = grid.Columns[1].GetCellContent(job);
		double companyStart = company.TranslatePoint(default, grid).X;
		Point titleRight = new Point(title.ActualWidth, 0);
		double titleEnd = title.TranslatePoint(titleRight, grid).X;

		Assert.That(title.Text, Is.EqualTo(job.Title));
		Assert.That(titleEnd, Is.LessThanOrEqualTo(companyStart));
		Assert.That(title.ToolTip, Is.EqualTo(job.Title));
		Assert.That(
			title.TextTrimming,
			Is.EqualTo(TextTrimming.CharacterEllipsis));
	}

	private static void CheckColumnAlignment(DataGrid grid)
	{
		foreach (DataGridColumn column in grid.Columns)
		{
			FrameworkElement firstCell = column.GetCellContent(grid.Items[0]);
			FrameworkElement secondCell = column.GetCellContent(grid.Items[1]);
			double firstOffset = firstCell.TranslatePoint(default, grid).X;
			double secondOffset = secondCell.TranslatePoint(default, grid).X;

			Assert.That(secondOffset, Is.EqualTo(firstOffset).Within(0.5));
		}
	}

	private static void CheckAppliedToggle(
		DataGrid grid, TabControl tabs, LibraryManager manager, int jobId)
	{
		tabs.SelectedIndex = 0;
		grid.UpdateLayout();
		Button applied = FindAppliedButton(grid, 0);
		Assert.That(applied.Content, Is.EqualTo("\u2717"));
		Assert.That(applied.IsEnabled, Is.True);
		ClickPostingButton(applied);
		Assert.That(grid.Items.Count, Is.Zero);
		CheckStoredStatus(manager, jobId, ApplicationStatus.Applied);

		tabs.SelectedIndex = 4;
		grid.UpdateLayout();
		Button interviewing = FindAppliedButton(grid, 0);
		Assert.That(interviewing.IsEnabled, Is.False);
		applied = FindAppliedButton(grid, 1);
		Assert.That(applied.Content, Is.EqualTo("\u2713"));
		Assert.That(applied.IsEnabled, Is.True);
		ClickPostingButton(applied);
		Assert.That(applied.Content, Is.EqualTo("\u2713"));
		CheckStoredStatus(manager, jobId, ApplicationStatus.Applied);

		ClickPostingButton(applied);
		Assert.That(grid.Items, Has.Count.EqualTo(1));
		CheckStoredStatus(manager, jobId, ApplicationStatus.NotApplied);

		tabs.SelectedIndex = 0;
		Assert.That(((Job)grid.Items[0]).Id, Is.EqualTo(jobId));
	}

	private static void CheckHideAndRestore(
		DataGrid grid, TabControl tabs, LibraryManager manager, int jobId)
	{
		grid.UpdateLayout();
		CheckActiveTabIndicator(tabs);
		DataGridColumn archiveColumn = grid.Columns[^1];
		Assert.That(archiveColumn.Header, Is.EqualTo("Hide"));
		Button hide = FindArchiveButton(grid, 0);
		Assert.That(hide.Content, Is.TypeOf<System.Windows.Shapes.Path>());
		Assert.That(
			AutomationProperties.GetName(hide),
			Is.EqualTo("Hide posting"));
		Assert.That(hide.IsEnabled, Is.True);
		ClickPostingButton(hide);
		Assert.That(grid.Items, Is.Empty);

		tabs.SelectedIndex = 5;
		grid.UpdateLayout();
		Assert.That(grid.Items, Has.Count.EqualTo(1));
		Job hiddenJob = (Job)grid.Items[0];
		Assert.That(hiddenJob.Id, Is.EqualTo(jobId));
		Assert.That(hiddenJob.IsArchived, Is.True);
		CheckActiveTabIndicator(tabs);
		Assert.That(archiveColumn.Header, Is.EqualTo("Restore"));
		Button restore = FindArchiveButton(grid, 0);
		Assert.That(restore.Content, Is.TypeOf<System.Windows.Shapes.Path>());
		Assert.That(
			AutomationProperties.GetName(restore),
			Is.EqualTo("Restore posting"));
		Assert.That(restore.IsEnabled, Is.True);
		ClickPostingButton(restore);
		Assert.That(grid.Items, Is.Empty);

		tabs.SelectedIndex = 0;
		Assert.That(grid.Items, Has.Count.EqualTo(1));
		Job restoredJob = (Job)grid.Items[0];
		Assert.That(restoredJob.Id, Is.EqualTo(jobId));
		List<Job> storedJobs = manager.JobQueries.GetJobsAsync()
			.GetAwaiter().GetResult();
		Assert.That(storedJobs.Exists(job => job.Id == jobId), Is.True);
	}

	private static void CheckActiveTabIndicator(TabControl tabs)
	{
		foreach (TabItem tab in tabs.Items)
		{
			tab.ApplyTemplate();
			Border indicator = (Border)tab.Template.FindName(
				"SelectedTabIndicator", tab);
			Visibility expected = tab.IsSelected
				? Visibility.Visible
				: Visibility.Collapsed;
			Assert.That(indicator.Visibility, Is.EqualTo(expected));
		}
	}

	private static Button FindArchiveButton(DataGrid grid, int row)
	{
		DataGridTemplateColumn column =
			(DataGridTemplateColumn)grid.Columns[^1];
		ContentPresenter cell =
			(ContentPresenter)column.GetCellContent(grid.Items[row]);
		cell.ApplyTemplate();
		return (Button)column.CellTemplate.FindName("ArchiveButton", cell);
	}

	private static void CheckPreviewAppliedMark(
		PostingPreview preview, Button gridButton)
	{
		TextBlock mark = (TextBlock)preview.FindName("PreviewAppliedMark");
		SolidColorBrush previewBrush = (SolidColorBrush)mark.Foreground;
		SolidColorBrush gridBrush = (SolidColorBrush)gridButton.Foreground;

		Assert.That(mark.Text, Is.EqualTo(gridButton.Content));
		Assert.That(previewBrush.Color, Is.EqualTo(gridBrush.Color));
	}

	private static void ClickPostingButton(Button button)
	{
		button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Dispatcher.CurrentDispatcher.Invoke(
			() => { }, DispatcherPriority.ApplicationIdle);
	}

	private static void CheckStoredStatus(
		LibraryManager manager, int jobId, ApplicationStatus expected)
	{
		List<Job> jobs = manager.JobQueries.GetJobsAsync()
			.GetAwaiter().GetResult();
		Job job = jobs.Find(candidate => candidate.Id == jobId)!;
		Assert.That(job.Status, Is.EqualTo(expected));
	}

	private static Button FindAppliedButton(DataGrid grid, int row)
	{
		DataGridTemplateColumn column =
			(DataGridTemplateColumn)grid.Columns[^3];
		ContentPresenter cell =
			(ContentPresenter)column.GetCellContent(grid.Items[row]);
		cell.ApplyTemplate();
		return (Button)column.CellTemplate.FindName("AppliedToggle", cell);
	}

	private static void CheckPriorityButton(
		DataGrid grid,
		LibraryManager manager,
		int jobId,
		int otherJobId)
	{
		Button priority = FindPriorityButton(grid, 1);
		Assert.That(priority.IsEnabled, Is.True);
		Assert.That(priority.FontWeight, Is.EqualTo(FontWeights.Normal));
		priority.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
		Dispatcher.CurrentDispatcher.Invoke(
			() => { }, DispatcherPriority.ApplicationIdle);

		List<Job> savedJobs = manager.JobQueries.GetJobsAsync()
			.GetAwaiter().GetResult();
		Job savedJob = savedJobs.Find(job => job.Id == jobId)!;
		Assert.That(savedJob.Priority, Is.EqualTo((int)JobPriority.Medium));
		Job otherJob = savedJobs.Find(job => job.Id == otherJobId)!;
		Assert.That(otherJob.Priority, Is.Null);
	}

	private static Button FindPriorityButton(DataGrid grid, int row)
	{
		DataGridTemplateColumn column =
			(DataGridTemplateColumn)grid.Columns[^2];
		ContentPresenter cell = (ContentPresenter)column.GetCellContent(
			grid.Items[row]);
		cell.ApplyTemplate();
		return (Button)column.CellTemplate.FindName("MediumPriority", cell);
	}

	private static void SavePreview(FrameworkElement dashboard)
	{
		RenderTargetBitmap image = new RenderTargetBitmap(
			(int)dashboard.ActualWidth,
			(int)dashboard.ActualHeight,
			96,
			96,
			PixelFormats.Pbgra32);

		DrawingVisual drawing = new DrawingVisual();

		using (DrawingContext context = drawing.RenderOpen())
		{
			Rect bounds = new Rect(
				0, 0, dashboard.ActualWidth, dashboard.ActualHeight);
			context.DrawRectangle(new VisualBrush(dashboard), null, bounds);
		}

		image.Render(drawing);
		PngBitmapEncoder encoder = new PngBitmapEncoder();
		encoder.Frames.Add(BitmapFrame.Create(image));
		string previewPath = Path.Combine(
			Path.GetTempPath(), "JobsDb-dashboard-preview.png");
		using FileStream output = File.Create(previewPath);
		encoder.Save(output);
		TestContext.AddTestAttachment(
			previewPath, "Database dashboard preview");
	}
}
