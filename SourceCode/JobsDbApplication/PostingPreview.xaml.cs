/////////////////////////////////////////////////////////////////////////////
// <copyright file="PostingPreview.xaml.cs" company="Digital Zen Works">
// Copyright © 2024 - 2026 Digital Zen Works.
// </copyright>
/////////////////////////////////////////////////////////////////////////////

namespace DigitalZenWorks.JobsDb.Application;

using System;
using System.Windows;
using System.Windows.Controls;
using DigitalZenWorks.JobsDb.Library.Models;

/// <summary>
/// Shows the selected posting's title, address, and description.
/// </summary>
internal sealed partial class PostingPreview : UserControl
{
	/// <summary>
	/// Identifies the rendered description's dependency property.
	/// </summary>
	public static readonly DependencyProperty DescriptionProperty =
		DependencyProperty.Register(
			nameof(Description),
			typeof(string),
			typeof(PostingPreview),
			new PropertyMetadata(string.Empty, OnDescriptionChanged));

	/// <summary>
	/// Initializes a new instance of the <see cref="PostingPreview"/> class.
	/// </summary>
	public PostingPreview()
	{
		InitializeComponent();
	}

	/// <summary>
	/// Gets or sets the description to render as text and links.
	/// </summary>
	public string? Description
	{
		get
		{
			return (string?)GetValue(DescriptionProperty);
		}

		set
		{
			SetValue(DescriptionProperty, value);
		}
	}

	/// <summary>
	/// Gets or sets the confirmation prompt for clearing an applied mark.
	/// </summary>
	internal Func<Window, bool>? ConfirmClearApplied { get; set; }

	private static void OnDescriptionChanged(
		DependencyObject sender, DependencyPropertyChangedEventArgs arguments)
	{
		PostingPreview preview = (PostingPreview)sender;
		string description = arguments.NewValue as string ?? string.Empty;
		preview.RenderDescription(description);
	}

	private void OpenLink(Uri address)
	{
		if (DataContext is JobsDashboardViewModel viewModel)
		{
			viewModel.OpenPosting(address);
		}
	}

	private void OpenPosting_Click(object sender, RoutedEventArgs arguments)
	{
		if (DataContext is JobsDashboardViewModel viewModel)
		{
			viewModel.OpenSelectedPosting();
		}
	}

	private async void Applied_Click(object sender, RoutedEventArgs arguments)
	{
		if (DataContext is JobsDashboardViewModel viewModel &&
			viewModel.SelectedJob is Job job)
		{
			await viewModel.ToggleAppliedAsync(
				job, nextJobId: null, RequestClearAppliedConfirmation)
				.ConfigureAwait(true);
		}
	}

	private async void Priority_Click(object sender, RoutedEventArgs arguments)
	{
		if (DataContext is JobsDashboardViewModel viewModel &&
			viewModel.SelectedJob is Job job &&
			sender is Button button &&
			button.CommandParameter is JobPriority priority)
		{
			await viewModel.SetPriorityAsync(job, priority, nextJobId: null)
				.ConfigureAwait(true);
		}
	}

	private bool RequestClearAppliedConfirmation()
	{
		Window? owner = Window.GetWindow(this);
		return owner != null && ConfirmClearApplied?.Invoke(owner) == true;
	}

	private void RenderDescription(string description)
	{
		PostingDescription.Format(
			DescriptionParagraph.Inlines, description, OpenLink);
	}
}
