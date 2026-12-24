using System.ComponentModel;
using Asura.App.ViewModels;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.App.Views;

/// <summary>What the drawer waits for: a password manager, the person, or the end of an agent's work.</summary>
public sealed partial class CredentialDrawer
{
    private static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan IdleNotice = TimeSpan.FromSeconds(30);

    // The longest deadline a provider has. A sign-in or a system prompt may
    // outlast the idle limit by this much and no more.
    private static readonly TimeSpan ProviderLimit = TimeSpan.FromMinutes(2);

    private readonly DispatcherTimer _timeout = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _waitingDelay = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly List<INotifyPropertyChanged> _blockers = [];
    private long _lastInput;
    private TimeSpan _grace;
    private CancellationTokenSource? _work;
    private string? _waiting;
    private bool _blockerChanged;
    private RuntimePanelViewModel? _blockedPanel;

    internal TimeProvider Time { get; set; } = TimeProvider.System;

    private Control? FocusedControl => TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Control;

    // Someone typing in the page or in another panel keeps their place.
    private bool FocusIsElsewhere => FocusedControl is { } focused and not TopLevel && !ReferenceEquals(focused, _invoker)
        && !this.IsVisualAncestorOf(focused) && !this.IsLogicalAncestorOf(focused);

    private void RestartTimer()
    {
        _timeout.Stop();
        _lastInput = Time.GetTimestamp();
        _grace = TimeSpan.Zero;
        ShowIdleNotice(null);
        if (IsVisible)
        {
            _timeout.Start();
        }
    }

    internal void CheckIdle()
    {
        var elapsed = Time.GetElapsedTime(_lastInput);
        if (_busy)
        {
            var needed = elapsed + IdleNotice - IdleLimit;
            _grace = needed > ProviderLimit ? ProviderLimit : needed > _grace ? needed : _grace;
        }

        var left = IdleLimit + _grace - elapsed;
        if (left <= TimeSpan.Zero)
        {
            Dismiss(restoreFocus: !FocusIsElsewhere);
            return;
        }

        ShowIdleNotice(_busy ? left < IdleNotice ? left : null : left <= IdleNotice ? left : null);
    }

    private void ShowIdleNotice(TimeSpan? left)
    {
        // The first line is announced once. The seconds under it only show.
        IdleRow.IsVisible = left.HasValue;
        IdleText.Text = left.HasValue ? WorkspacesText.CredentialIdleNotice : string.Empty;
        IdleTime.Text = left is { } time
            ? WorkspacesText.CredentialIdleTime((long)Math.Ceiling(time.TotalSeconds))
            : string.Empty;
    }

    private void OnStayOpen(object? sender, RoutedEventArgs args)
    {
        RestartTimer();
        FocusView();
    }

    /// <summary>
    /// Starts a part of the work that Cancel can stop. A site login keeps the
    /// token it was found with, and closing the drawer has to reach it through
    /// that token. So a finished source is replaced and never disposed.
    /// </summary>
    private void BeginStep(CredentialPanelRequest request) =>
        _work = CancellationTokenSource.CreateLinkedTokenSource(request.Token);

    private CancellationToken Work => _work?.Token ?? CancellationToken.None;

    /// <summary>Names the password manager the drawer waits for and lets the person cancel.</summary>
    private void Wait(string? name)
    {
        _waiting = name;
        UpdateWaiting();
    }

    private void UpdateWaiting()
    {
        var visible = _busy && !CodePending && !_waitingDelay.IsEnabled;
        WaitingRow.IsVisible = visible;
        WaitingText.Text = !visible ? string.Empty
            : _waiting is { } name ? WorkspacesText.CredentialWaiting(name) : WorkspacesText.CredentialWorking;
        WaitingCancel.IsVisible = _waiting is not null;
        WaitingCancel.IsEnabled = _work?.IsCancellationRequested == false;
        WaitingActivity.Activity = new ActivitySummary(Running: visible ? 1 : 0, Animate: visible);
    }

    private void OnWaitingCancel(object? sender, RoutedEventArgs args) => CancelWork();

    private bool CancelWork()
    {
        if (!_busy || _waiting is null || _work is not { IsCancellationRequested: false } work)
        {
            return false;
        }

        work.Cancel();
        UpdateWaiting();
        return true;
    }

    private void ShowBlocked(MainWindowViewModel host)
    {
        StopWatching();
        _blockedPanel = host.ActivePanel;
        Watch(host);
        Watch(host.ApplicationSecurityEditor);
        Watch(host.AgentChat);
        Watch(host.ActivePanel);
        Blocked.IsVisible = true;
        PickerAdd.IsVisible = false;
        Blocked.Body = host.ApplicationSecurityEditor.IsLocked ? WorkspacesText.CredentialBlockedLocked
            : host.AgentChat?.IsBusy == true ? WorkspacesText.CredentialBlockedChat
            : host.HasRunningAgent || host.ActivePanel?.IsAgentActive == true ? WorkspacesText.CredentialBlockedAgent
            : WorkspacesText.CredentialBlockedCanvas;
    }

    private void Watch(INotifyPropertyChanged? source)
    {
        if (source is not null)
        {
            _blockers.Add(source);
            source.PropertyChanged += OnBlockerChanged;
        }
    }

    private void StopWatching()
    {
        foreach (var source in _blockers)
        {
            source.PropertyChanged -= OnBlockerChanged;
        }

        _blockers.Clear();
        _blockedPanel = null;
    }

    private void OnBlockerChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (_blockerChanged)
        {
            return;
        }

        _blockerChanged = true;
        Dispatcher.UIThread.Post(() =>
        {
            _blockerChanged = false;
            if (_blockers.Count == 0 || _invoker is not { } invoker || DataContext is not MainWindowViewModel host)
            {
                return;
            }

            // It opens only for the panel it was asked for, and only while the person may still be waiting.
            var panel = _blockedPanel;
            if (!ReferenceEquals(host.ActivePanel, panel) || Time.GetElapsedTime(_lastInput) >= IdleLimit)
            {
                Dismiss(restoreFocus: !FocusIsElsewhere);
                return;
            }

            if (!host.CanShowCredentials)
            {
                ShowBlocked(host);
                return;
            }

            // Show checks the same rule again before it reads anything. Opening
            // isn't something the person did, so it starts no new idle limit.
            var elsewhere = FocusIsElsewhere ? FocusedControl : null;
            var lastInput = _lastInput;
            Show(invoker, panel);
            _lastInput = lastInput;
            elsewhere?.Focus();
        });
    }
}
