/////////////////////////////////////////////////////////////////////////////
// <copyright file="MainWindow.xaml.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Application;

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using DigitalZenWorks.JobsDb.Library.Models;
using Microsoft.Win32;

/// <summary>
/// Presents the dashboard and forwards load requests to its view model.
/// </summary>
internal sealed partial class MainWindow : Window
{
	private readonly JobsDashboardViewModel viewModel;
	private readonly string? themePreferencePath;
	private readonly Func<Window, bool> confirmClearApplied;
	private Window? previewWindow;
	private GridLength dockedPreviewHeight;
	private double dockedPreviewMinimumHeight;

	/// <summary>
	/// Initializes a new instance of the <see cref="MainWindow"/> class.
	/// </summary>
	/// <param name="viewModel">
	/// The source of the dashboard's data and actions.
	/// </param>
	/// <param name="themePreferencePath">
	/// The preferences file, or null to use the default for this window.
	/// </param>
	/// <param name="startupWorkArea">
	/// The usable desktop area, or null to use the primary display.
	/// </param>
	/// <param name="confirmClearApplied">
	/// The confirmation prompt, or null to show the standard dialog.
	/// </param>
	internal MainWindow(
		JobsDashboardViewModel viewModel,
		string? themePreferencePath = null,
		Rect? startupWorkArea = null,
		Func<Window, bool>? confirmClearApplied = null)
	{
		ArgumentNullException.ThrowIfNull(viewModel);
		InitializeComponent();
		Rect workArea = startupWorkArea ?? SystemParameters.WorkArea;
		FitToWorkArea(workArea);
		this.viewModel = viewModel;
		this.confirmClearApplied =
			confirmClearApplied ?? ShowClearAppliedConfirmation;
		PostingPreviewPane.ConfirmClearApplied = this.confirmClearApplied;
		DataContext = viewModel;
		Binding archiveHeader = new Binding(
			nameof(JobsDashboardViewModel.ArchiveColumnHeader));
		archiveHeader.Source = viewModel;
		BindingOperations.SetBinding(
			ArchiveColumn, DataGridColumn.HeaderProperty, archiveHeader);
		this.themePreferencePath = themePreferencePath;
		string theme = DashboardThemePreference.Load(themePreferencePath);
		ApplyTheme(theme);
		ThemeSelector.SelectedValue = theme;
		ThemeSelector.SelectionChanged += ThemeSelector_SelectionChanged;
		Loaded += MainWindow_Loaded;
	}

	private static bool ShowClearAppliedConfirmation(Window owner)
	{
		MessageBoxResult result = MessageBox.Show(
			owner,
			"Clear the Applied mark for this posting?",
			"Clear Applied Mark",
			MessageBoxButton.YesNo,
			MessageBoxImage.Question,
			MessageBoxResult.No);
		return result == MessageBoxResult.Yes;
	}

	private static DependencyObject? FindPostingDoubleClickTarget(
		DependencyObject? element, Control surface)
	{
		while (element != null)
		{
			if (element is ButtonBase or Hyperlink or ScrollBar or Thumb)
			{
				return null;
			}

			if (element == surface || element is DataGridRow)
			{
				return element;
			}

			element = element switch
			{
				FrameworkContentElement content =>
					content.Parent ?? ContentOperations.GetParent(content),
				ContentElement content => ContentOperations.GetParent(content),
				Visual visual => VisualTreeHelper.GetParent(visual),
				_ => null
			};
		}

		return null;
	}

	private void FitToWorkArea(Rect workArea)
	{
		MinWidth = Math.Min(MinWidth, workArea.Width);
		MinHeight = Math.Min(MinHeight, workArea.Height);
		Width = Math.Min(Width, workArea.Width);
		Height = Math.Min(Height, workArea.Height);

		double horizontalSpace = workArea.Width - Width;
		double verticalSpace = workArea.Height - Height;
		Left = workArea.Left + (horizontalSpace / 2);
		Top = workArea.Top + (verticalSpace / 2);
	}

	// WPF marks runtime Fluent theme selection as experimental.
#pragma warning disable WPF0001
	private void ApplyTheme(string theme)
	{
		ThemeMode mode = theme switch
		{
			"System" => ThemeMode.System,
			"Light" => ThemeMode.Light,
			_ => ThemeMode.Dark
		};

		ThemeMode = mode;
		if (previewWindow != null)
		{
			previewWindow.ThemeMode = mode;
		}
	}

#pragma warning restore WPF0001

	private void ThemeSelector_SelectionChanged(
		object sender, SelectionChangedEventArgs e)
	{
		if (ThemeSelector.SelectedValue is string theme)
		{
			ApplyTheme(theme);
			SaveTheme(theme);
		}
	}

	private void SaveTheme(string theme)
	{
		if (themePreferencePath == null)
		{
			return;
		}

		try
		{
			DashboardThemePreference.Save(themePreferencePath, theme);
		}
		catch (Exception exception) when (
			exception is IOException or UnauthorizedAccessException)
		{
			MessageBox.Show(
				this,
				"The theme changed, but JobsDb could not save the preference.",
				"Theme preference",
				MessageBoxButton.OK,
				MessageBoxImage.Warning);
		}
	}

	private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
	{
		Loaded -= MainWindow_Loaded;
		await viewModel.LoadJobsAsync().ConfigureAwait(true);
	}

	private async void Priority_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button button &&
			button.DataContext is Job job &&
			button.CommandParameter is JobPriority priority)
		{
			Job? nextJob = FindAdjacentPosting(job);
			await viewModel.SetPriorityAsync(job, priority, nextJob?.Id)
				.ConfigureAwait(true);
		}
	}

	private async void Applied_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button button && button.DataContext is Job job)
		{
			Job? nextJob = FindAdjacentPosting(job);
			await viewModel.ToggleAppliedAsync(
				job, nextJob?.Id, () => confirmClearApplied(this))
				.ConfigureAwait(true);
		}
	}

	private async void Archive_Click(object sender, RoutedEventArgs arguments)
	{
		if (sender is Button button && button.DataContext is Job job)
		{
			Job? nextJob = FindAdjacentPosting(job);
			await viewModel.ToggleArchivedAsync(job, nextJob?.Id)
				.ConfigureAwait(true);
		}
	}

	private Job? FindAdjacentPosting(Job job)
	{
		int rowIndex = JobsGrid.Items.IndexOf(job);
		if (rowIndex < 0 || JobsGrid.Items.Count < 2)
		{
			return null;
		}

		int nextIndex = rowIndex + 1;
		if (nextIndex == JobsGrid.Items.Count)
		{
			nextIndex = rowIndex - 1;
		}

		return JobsGrid.Items[nextIndex] as Job;
	}

	private Window CreatePreviewWindow()
	{
		PostingPreview preview = new PostingPreview();
		preview.ConfirmClearApplied = confirmClearApplied;
		Binding descriptionBinding = new Binding(
			nameof(JobsDashboardViewModel.SelectedDescription));
		preview.SetBinding(
			PostingPreview.DescriptionProperty, descriptionBinding);
		preview.Margin = new Thickness(12);

		Window window = new Window();
		window.Title = "Posting Preview";
		window.Owner = this;
		window.DataContext = viewModel;
		window.Content = preview;
		window.Width = 680;
		window.Height = 520;
		window.MinWidth = 420;
		window.MinHeight = 280;
		window.ShowInTaskbar = false;
		window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
		window.Closed += PreviewWindow_Closed;
		return window;
	}

	private void Posting_MouseDoubleClick(
		object sender, MouseButtonEventArgs arguments)
	{
		if (arguments.ChangedButton != MouseButton.Left ||
			sender is not Control surface)
		{
			return;
		}

		DependencyObject? source = arguments.OriginalSource as DependencyObject;
		DependencyObject? target = FindPostingDoubleClickTarget(
			source, surface);
		if (target is DataGridRow row && row.Item is Job job)
		{
			JobsGrid.SelectedItem = job;
		}
		else if (target != PostingPreviewPane || viewModel.SelectedJob == null)
		{
			return;
		}

		ShowPostingPreview();
		arguments.Handled = true;
	}

	private void ShowPostingPreview()
	{
		if (previewWindow != null)
		{
			previewWindow.Activate();
			return;
		}

		Window window = CreatePreviewWindow();
		previewWindow = window;
		string theme = ThemeSelector.SelectedValue as string ?? "Dark";
		ApplyTheme(theme);
		window.Show();

		dockedPreviewHeight = PreviewRow.Height;
		dockedPreviewMinimumHeight = PreviewRow.MinHeight;
		PreviewRow.MinHeight = 0;
		PreviewRow.Height = new GridLength(0);
		PreviewSplitter.Visibility = Visibility.Collapsed;
		PostingPreviewPane.Visibility = Visibility.Collapsed;
	}

	private void PreviewWindow_Closed(object? sender, EventArgs arguments)
	{
		previewWindow = null;
		PreviewRow.Height = dockedPreviewHeight;
		PreviewRow.MinHeight = dockedPreviewMinimumHeight;
		PreviewSplitter.Visibility = Visibility.Visible;
		PostingPreviewPane.Visibility = Visibility.Visible;
	}

	private async void ImportEmails_Click(object sender, RoutedEventArgs e)
	{
		OpenFolderDialog dialog = new OpenFolderDialog();
		dialog.Title = "Select a folder containing email exports";

		if (dialog.ShowDialog(this) == true)
		{
			await viewModel.ImportEmailsAsync(dialog.FolderName)
				.ConfigureAwait(true);
		}
	}

	private async void ReloadJobs_Click(object sender, RoutedEventArgs e)
	{
		await viewModel.LoadJobsAsync().ConfigureAwait(true);
	}
}
