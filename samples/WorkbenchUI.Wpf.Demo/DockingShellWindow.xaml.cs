using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AvalonDock.Layout;
using WorkbenchUI.Wpf.Controls;
using WorkbenchUI.Wpf.Docking;
using WorkbenchUI.Wpf.Theming;
using WorkbenchUI.Wpf.Viewport3D;

namespace WorkbenchUI.Wpf.Demo;

/// <summary>
/// Integrated CAE workflow demo shell linking Study Setup, async Solver Convergence monitoring,
/// live 3D Post-Processing (Static Kirsch + Transient Cantilever), MultiHeaderDataGrid results,
/// interactive CommandConsole REPL, and AI AgentChatView telemetry inside an AvalonDock workspace.
/// </summary>
public partial class DockingShellWindow : WorkbenchWindow
{
    private static readonly string LayoutPath =
        Path.Combine(Path.GetTempPath(), "WorkbenchUI.Wpf.Demo.workflow.docklayout.xml");

    private sealed record ShellDocument(
        string Title,
        string LegendTitle,
        WorkbenchViewport Viewport,
        ColorScale Scale,
        FrameworkElement Content,
        Dictionary<TreeNode, ViewportMesh> NodeToMesh,
        Dictionary<ViewportMesh, TreeNode> MeshToNode);

    private readonly LogBuffer _logBuffer = new(capacity: 2000);
    private readonly Dictionary<string, object> _contentMap;
    private readonly List<ShellDocument> _documents = [];
    private readonly ObservableCollection<ViewportMesh> _staticMeshes = [];
    private readonly ObservableCollection<ViewportMesh> _transientMeshes = [];
    private readonly ViewportMesh _staticPlate;
    private readonly ViewportMesh _transientPlate;
    private readonly ColorScale _staticScale;
    private readonly double[][] _transientFrames;
    private readonly SectionPlane _sectionPlane = new(0, 0, 0, 1, 0, 0);

    private string? _defaultLayout;
    private ShellDocument? _activeViewportDocument;
    private bool _syncingSelection;
    private bool _syncingWorkflow;
    private bool _isClosing;
    private CancellationTokenSource? _solveCts;
    private Task? _activeSolveTask;
    private CancellationTokenSource? _chatCts;
    private double _lastSolvedStress = ShellScenes.NominalStress;

    public DockingShellWindow()
    {
        InitializeComponent();

        _contentMap = new Dictionary<string, object>
        {
            ["Shell.ModelTree"] = Tree,
            ["Shell.Properties"] = Props,
            ["Shell.Legend"] = LegendHost,
            ["Shell.Log"] = Console,
            ["Shell.CommandConsole"] = ReplConsole,
            ["Shell.Assistant"] = AssistantChat,
            ["Shell.Doc.Setup"] = SetupView,
            ["Shell.Doc.Monitor"] = MonitorView,
            ["Shell.Doc.Static"] = StaticDoc,
            ["Shell.Doc.Transient"] = TransientDoc,
            ["Shell.Doc.Results"] = ResultsView,
        };

        // ---- Static document (Kirsch plate with hole + boss) ----
        var staticScene = ShellScenes.CreateStaticScene();
        _staticPlate = staticScene.Plate;
        _staticMeshes.Add(_staticPlate);
        _staticMeshes.Add(staticScene.Boss);

        _staticScale = new ColorScale
        {
            ColorMap = ColorMap.Jet,
            Minimum = 0.0,
            Maximum = 3.0 * ShellScenes.NominalStress,
        };
        ViewportStatic.ColorScale = _staticScale;
        ViewportStatic.MeshSource = _staticMeshes;
        ViewportStatic.ProbeLabelFormatter = r =>
            FormattableString.Invariant($"σ_vM = {r.ScalarValue:0.0} MPa (N{r.NodeIndex})");
        ViewportStatic.ProbePicked += OnProbePicked;

        // ---- Transient document (damped free vibration of cantilever beam) ----
        var transientScene = ShellScenes.CreateTransientScene();
        _transientPlate = transientScene.Plate;
        _transientFrames = transientScene.Frames;
        _transientMeshes.Add(_transientPlate);

        var transientScale = new ColorScale
        {
            ColorMap = ColorMap.Jet,
            Minimum = 0.0,
            Maximum = ShellScenes.TipAmplitude,
        };
        ViewportTransient.ColorScale = transientScale;
        ViewportTransient.MeshSource = _transientMeshes;
        Playback.FrameCount = ShellScenes.TransientFrameCount;

        // ---- Document contexts + ModelTree ----
        _documents.Add(CreateViewportDocument(
            "3D Static: Plate with Hole", "Stress [MPa]", ViewportStatic, _staticScale, StaticDoc,
            [_staticPlate, staticScene.Boss]));
        _documents.Add(CreateViewportDocument(
            "3D Transient: Cantilever Beam", "|u| [mm]", ViewportTransient, transientScale, TransientDoc,
            [_transientPlate]));

        Tree.ItemsSource = BuildModelTree();
        Tree.SelectionChanged += OnTreeSelectionChanged;

        foreach (var document in _documents)
        {
            var doc = document;
            doc.Viewport.SelectionChanged += (_, _) => OnViewportSelectionChanged(doc);
            doc.Viewport.HoverChanged += (_, _) => OnViewportHoverChanged(doc);
            doc.Viewport.GeometryBuildCompleted += (_, _) => OnGeometryBuildCompleted(doc);
        }

        SetActiveViewportDocument(_documents[0]);
        Dock.ActiveContentChanged += OnActiveContentChanged;
        ShowViewportProperties(_documents[0]);

        // ---- Workflow events ----
        SetupView.ParametersChanged += OnStudyParametersChanged;
        SetupView.SolveRequested += OnSolveRequested;
        MonitorView.SolveRequested += OnSolveRequested;
        MonitorView.StopRequested += OnStopSolveClick;

        // ---- Logs, REPL & AI Assistant ----
        Console.Source = _logBuffer;
        _logBuffer.Append(LogLevel.Info, "Study ready: Plate with Hole (Kirsch analytical static + Cantilever modal transient).");

        InitializeReplConsole();
        InitializeAssistantChat();

        Loaded += (_, _) => _defaultLayout ??= DockLayout.SaveToString(Dock);
        Closed += (_, _) =>
        {
            _isClosing = true;
            _solveCts?.Cancel();
            _chatCts?.Cancel();
        };
    }

    // ================= Workflow Rail <-> AvalonDock Synchronization =================

    private void OnWorkflowRailSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingWorkflow || WorkflowRail.SelectedItem is not ProcessRailItem { Tag: string contentId })
        {
            return;
        }

        _syncingWorkflow = true;
        try
        {
            ActivateContentById(contentId);
        }
        finally
        {
            _syncingWorkflow = false;
        }
    }

    private void OnActiveContentChanged(object? sender, EventArgs e)
    {
        var active = Dock.ActiveContent;

        // Update 3D legend & property inspector when switching between Static and Transient viewports.
        var viewportDoc = _documents.FirstOrDefault(d => ReferenceEquals(active, d.Content));
        if (viewportDoc is not null && !ReferenceEquals(viewportDoc, _activeViewportDocument))
        {
            SetActiveViewportDocument(viewportDoc);
            UpdatePropertyTarget();
        }

        if (_syncingWorkflow)
        {
            return;
        }

        var targetIndex = active switch
        {
            _ when ReferenceEquals(active, SetupView) => 0,
            _ when ReferenceEquals(active, MonitorView) => 1,
            _ when ReferenceEquals(active, StaticDoc) || ReferenceEquals(active, TransientDoc) => 2,
            _ when ReferenceEquals(active, ResultsView) => 3,
            _ => -1,
        };

        if (targetIndex >= 0 && WorkflowRail.SelectedIndex != targetIndex)
        {
            _syncingWorkflow = true;
            try
            {
                WorkflowRail.SelectedIndex = targetIndex;
            }
            finally
            {
                _syncingWorkflow = false;
            }
        }
    }

    private void ActivateContentById(string contentId)
    {
        if (Dock?.Layout is null)
        {
            return;
        }

        var doc = Dock.Layout.Descendents().OfType<LayoutContent>()
            .Concat(Dock.Layout.Hidden)
            .FirstOrDefault(c => c.ContentId == contentId);

        if (doc is null)
        {
            return;
        }

        if (doc is LayoutAnchorable anchorable)
        {
            anchorable.Show();
        }

        doc.IsActive = true;
    }

    // ================= Study Setup -> Solve -> Results Pipeline =================

    private void OnStudyParametersChanged(object? sender, EventArgs e)
    {
        MarkDownstreamStale();
        StatusMessage.Text = "Study modified — run Solve to refresh results";
        _logBuffer.Append(
            LogLevel.Warning,
            FormattableString.Invariant(
                $"Study parameters updated (Material={SetupView.SelectedMaterialName}, Load={SetupView.NominalStress:0.#} MPa, Allowable={SetupView.AllowableStressMax:0.#} MPa)."));
    }

    private void MarkDownstreamStale()
    {
        RailSolveItem.State = ProcessChapterState.Stale;
        RailResults3DItem.State = ProcessChapterState.Stale;
        RailMatrixItem.State = ProcessChapterState.Stale;
        ResultsView.MarkStale();
    }

    private async void OnSolveRequested(object? sender, EventArgs e)
    {
        try
        {
            await RunStudySolveAsync();
        }
        catch (Exception ex)
        {
            _logBuffer.Append(LogLevel.Error, $"Solver execution failed: {ex.Message}");
            if (!_isClosing)
            {
                StatusMessage.Text = "Solve failed";
                if (IsLoaded)
                {
                    Toasts.Show($"Solve failed: {ex.Message}", ToastLevel.Error);
                }
            }
        }
    }

    internal async Task RunStudySolveAsync()
    {
        if (_isClosing)
        {
            return;
        }

        var previousTask = _activeSolveTask;
        _solveCts?.Cancel();
        using var cts = new CancellationTokenSource();
        _solveCts = cts;
        var token = cts.Token;
        var converged = false;
        var nominalStress = SetupView.NominalStress;
        Task<bool>? iterationTask = null;

        try
        {
            if (previousTask is not null)
            {
                try
                {
                    await previousTask;
                }
                catch (OperationCanceledException)
                {
                }
            }

            if (_isClosing || !ReferenceEquals(_solveCts, cts))
            {
                return;
            }

            if (token.IsCancellationRequested)
            {
                _logBuffer.Append(LogLevel.Warning, "Solver run cancelled by user.");
                StatusMessage.Text = "Solve cancelled";
                MonitorView.SetSolvingState(false, "Cancelled");
                if (IsLoaded)
                {
                    Toasts.Show("Solver run cancelled.", ToastLevel.Warning);
                }

                return;
            }

            nominalStress = SetupView.NominalStress;
            var allowableStress = SetupView.AllowableStressMax;

            SetSolvingUiState(true);
            MonitorView.ResetConvergenceTraces();
            MonitorView.SetSolvingState(true, $"Solving ({nominalStress:0.#} MPa)...");
            StatusMessage.Text = $"Solving {StudyNameBox.Text}...";
            _logBuffer.Append(
                LogLevel.Info,
                FormattableString.Invariant($"Solver started: NominalLoad={nominalStress:0.#} MPa, Allowable={allowableStress:0.#} MPa."));

            iterationTask = ExecuteResidualIterationsAsync(token);
            _activeSolveTask = iterationTask;

            converged = await iterationTask;
            if (converged && !_isClosing && ReferenceEquals(_solveCts, cts) && !token.IsCancellationRequested)
            {
                ApplySolvedResults(nominalStress, allowableStress);
            }
        }
        catch (OperationCanceledException)
        {
            if (!_isClosing && ReferenceEquals(_solveCts, cts))
            {
                _logBuffer.Append(LogLevel.Warning, "Solver run cancelled by user.");
                StatusMessage.Text = "Solve cancelled";
                MonitorView.SetSolvingState(false, "Cancelled");
                if (IsLoaded)
                {
                    Toasts.Show("Solver run cancelled.", ToastLevel.Warning);
                }
            }
        }
        finally
        {
            if (iterationTask is not null && ReferenceEquals(_activeSolveTask, iterationTask))
            {
                _activeSolveTask = null;
            }

            if (ReferenceEquals(_solveCts, cts))
            {
                _solveCts = null;
                if (!_isClosing)
                {
                    SetSolvingUiState(false);
                    if (converged)
                    {
                        MonitorView.SetSolvingState(false, $"Converged ({nominalStress:0.#} MPa)");
                    }
                }
            }
        }
    }

    private async Task<bool> ExecuteResidualIterationsAsync(CancellationToken token)
    {
        var random = new Random(42);
        var disp = 1.0;
        var force = 4.5;

        for (var i = 0; i < 65; i++)
        {
            token.ThrowIfCancellationRequested();

            var decay = 0.72 + random.NextDouble() * 0.06;
            disp *= decay;
            force *= decay;

            MonitorView.DisplacementResidual.Append(disp);
            MonitorView.ForceResidual.Append(force);

            if (disp < 1e-6 && force < 1e-6)
            {
                return true;
            }

            await Task.Delay(24, token);
        }

        return true;
    }

    private void ApplySolvedResults(double nominalStress, double allowableStress)
    {
        _lastSolvedStress = nominalStress;

        var newScalars = ShellScenes.ComputeKirschScalars(nominalStress);
        _staticPlate.ScalarValues = newScalars;
        _staticScale.Minimum = 0.0;
        _staticScale.Maximum = 3.0 * nominalStress;

        MonitorView.UpdateStressDistribution(newScalars);
        ResultsView.Recalculate(nominalStress, allowableStress, solved: true);

        RailSetupItem.State = ProcessChapterState.Completed;
        RailSolveItem.State = ProcessChapterState.Completed;
        RailResults3DItem.State = ProcessChapterState.Completed;
        RailMatrixItem.State = ProcessChapterState.Completed;

        var sfLabel = FormatSafetyFactor(ResultsView.MinSafetyFactor);
        StatusMessage.Text = FormattableString.Invariant(
            $"Converged — Peak σ_vM = {ResultsView.PeakVonMises:0.0} MPa, Min Safety = {sfLabel}");

        _logBuffer.Append(
            LogLevel.Info,
            FormattableString.Invariant(
                $"Solve converged cleanly. Peak σ_vM={ResultsView.PeakVonMises:0.0} MPa, MinSafety={sfLabel}."));
        if (IsLoaded && !_isClosing)
        {
            Toasts.Show(
                $"Study converged (Peak {ResultsView.PeakVonMises:0.0} MPa, SF {sfLabel}).",
                ResultsView.MinSafetyFactor < 1.25 ? ToastLevel.Warning : ToastLevel.Success);
        }
    }

    private static string FormatSafetyFactor(double sf) =>
        double.IsFinite(sf) ? string.Create(CultureInfo.InvariantCulture, $"{sf:0.00}x") : "N/A";

    private void SetSolvingUiState(bool isSolving)
    {
        RibbonSolveButton.IsEnabled = !isSolving;
        RibbonStopButton.IsEnabled = isSolving;
        SolveProgressHost.Visibility = isSolving ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnStopSolveClick(object? sender, EventArgs e) => _solveCts?.Cancel();

    // ================= ModelTree <-> Viewport Selection Sync =================

    private ShellDocument CreateViewportDocument(
        string title, string legendTitle, WorkbenchViewport viewport, ColorScale scale,
        FrameworkElement content, IReadOnlyList<ViewportMesh> parts)
    {
        var nodeToMesh = new Dictionary<TreeNode, ViewportMesh>();
        var meshToNode = new Dictionary<ViewportMesh, TreeNode>();
        foreach (var mesh in parts)
        {
            var node = new TreeNode { Name = mesh.Name ?? "(Unnamed)", IsVisible = mesh.IsVisible };
            node.PropertyChanged += OnTreeNodePropertyChanged;
            nodeToMesh[node] = mesh;
            meshToNode[mesh] = node;
        }

        return new ShellDocument(title, legendTitle, viewport, scale, content, nodeToMesh, meshToNode);
    }

    private TreeNode[] BuildModelTree() =>
        [.. _documents.Select(doc =>
        {
            var root = new TreeNode { Name = doc.Title, IsExpanded = true };
            foreach (var node in doc.NodeToMesh.Keys)
            {
                root.Children.Add(node);
            }

            return root;
        })];

    private void OnTreeNodePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not TreeNode node || FindMesh(node) is not { } mesh)
        {
            return;
        }

        if (e.PropertyName == nameof(TreeNode.IsVisible))
        {
            mesh.IsVisible = node.IsVisible != false;
        }
        else if (e.PropertyName == nameof(TreeNode.Name))
        {
            mesh.Name = node.Name;
        }
    }

    private ViewportMesh? FindMesh(TreeNode node) =>
        _documents.Select(d => d.NodeToMesh.GetValueOrDefault(node)).FirstOrDefault(m => m is not null);

    private void OnTreeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection)
        {
            return;
        }

        _syncingSelection = true;
        try
        {
            var selected = Tree.GetSelectedNodes().OfType<TreeNode>().ToHashSet();
            foreach (var doc in _documents)
            {
                doc.Viewport.Selection.Clear();
                foreach (var (node, mesh) in doc.NodeToMesh)
                {
                    if (selected.Contains(node))
                    {
                        doc.Viewport.Selection.AddPart(mesh);
                    }
                }
            }

            UpdatePropertyTarget();
            UpdateSelectionStatus();
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void OnViewportSelectionChanged(ShellDocument doc)
    {
        if (_syncingSelection)
        {
            UpdateSelectionStatus();
            return;
        }

        _syncingSelection = true;
        try
        {
            foreach (var (node, mesh) in doc.NodeToMesh)
            {
                node.IsSelected = doc.Viewport.Selection.IsPartSelected(mesh);
            }

            UpdatePropertyTarget();
            UpdateSelectionStatus();
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void UpdateSelectionStatus()
    {
        var parts = _documents.Sum(d => d.Viewport.Selection.PartCount);
        var faces = _documents.Sum(d => d.Viewport.Selection.FaceCount);
        var nodes = _documents.Sum(d => d.Viewport.Selection.NodeCount);
        SelectionStatus.Text = parts + faces + nodes == 0
            ? "Selection: None"
            : string.Create(CultureInfo.InvariantCulture, $"Selection: {parts} part(s) / {faces} face(s) / {nodes} node(s)");
    }

    private void OnViewportHoverChanged(ShellDocument doc)
    {
        HoverStatus.Text = doc.Viewport.HoverInfo switch
        {
            null => "Hover: -",
            { IsPart: true } h => $"Hover: {h.Mesh.Name}",
            { NodeIndex: >= 0 } h => $"Hover: {h.Mesh.Name} Node {h.NodeIndex}",
            { } h => $"Hover: {h.Mesh.Name} Face {h.TriangleIndex}",
        };
    }

    // ================= PropertyGrid =================

    private void UpdatePropertyTarget()
    {
        foreach (var doc in _documents)
        {
            var mesh = doc.Viewport.Selection.SelectedParts.FirstOrDefault();
            if (mesh is not null && doc.MeshToNode.TryGetValue(mesh, out var node))
            {
                ShowPartProperties(mesh, node);
                return;
            }
        }

        ShowViewportProperties(_activeViewportDocument ?? _documents[0]);
    }

    private void ShowPartProperties(ViewportMesh mesh, TreeNode node)
    {
        var name = new TextPropertyItem { Name = "Name", Category = "General", Value = mesh.Name };
        name.PropertyChanged += OnValueChanged(() =>
        {
            if (!string.IsNullOrWhiteSpace(name.Value))
            {
                node.Name = name.Value;
            }
        });

        var visible = new BoolPropertyItem { Name = "Visible", Category = "General", Value = mesh.IsVisible };
        visible.PropertyChanged += OnValueChanged(() => Tree.SetVisibility(node, visible.Value));

        var color = new ColorPropertyItem
        {
            Name = "Part Color",
            Category = "Display",
            Value = mesh.Color,
            IsAlphaEnabled = false,
        };
        color.PropertyChanged += OnValueChanged(() => mesh.Color = color.Value);

        var opacity = new NumericPropertyItem
        {
            Name = "Opacity",
            Category = "Display",
            Value = mesh.Opacity,
            Minimum = 0.1,
            Maximum = 1.0,
            Increment = 0.1,
            Format = "0.0",
        };
        opacity.PropertyChanged += OnValueChanged(() =>
        {
            if (opacity.Value is { } v)
            {
                mesh.Opacity = v;
            }
        });

        var edges = new BoolPropertyItem { Name = "Show Edges", Category = "Display", Value = mesh.ShowEdges };
        edges.PropertyChanged += OnValueChanged(() => mesh.ShowEdges = edges.Value);

        Props.ItemsSource = new PropertyItem[] { name, visible, color, opacity, edges };
    }

    private void ShowViewportProperties(ShellDocument doc)
    {
        var viewport = doc.Viewport;

        var deformScale = new NumericPropertyItem
        {
            Name = "Deformation Scale",
            Category = "Viewport",
            Value = viewport.DeformationScale,
            Minimum = 0.0,
            Maximum = 1000.0,
            Increment = 1.0,
            Format = "0.#",
        };
        deformScale.PropertyChanged += OnValueChanged(() =>
        {
            if (deformScale.Value is { } v)
            {
                viewport.DeformationScale = v;
            }
        });

        var ortho = new BoolPropertyItem
        {
            Name = "Orthographic",
            Category = "Viewport",
            Value = viewport.Projection == ViewportProjection.Orthographic,
        };
        ortho.PropertyChanged += OnValueChanged(() => viewport.Projection =
            ortho.Value ? ViewportProjection.Orthographic : ViewportProjection.Perspective);

        var contours = new BoolPropertyItem { Name = "Contours", Category = "Viewport", Value = viewport.ShowContours };
        contours.PropertyChanged += OnValueChanged(() =>
        {
            viewport.ShowContours = contours.Value;
            RibbonContoursToggle.IsChecked = contours.Value;
        });

        var hover = new BoolPropertyItem
        {
            Name = "Hover Pre-highlight",
            Category = "Viewport",
            Value = viewport.IsHoverHighlightEnabled,
        };
        hover.PropertyChanged += OnValueChanged(() => viewport.IsHoverHighlightEnabled = hover.Value);

        Props.ItemsSource = new PropertyItem[] { deformScale, ortho, contours, hover };
    }

    private static PropertyChangedEventHandler OnValueChanged(Action apply) =>
        (_, e) =>
        {
            if (e.PropertyName == nameof(TextPropertyItem.Value))
            {
                apply();
            }
        };

    private void SetActiveViewportDocument(ShellDocument doc)
    {
        _activeViewportDocument = doc;
        Legend.Scale = doc.Scale;
        Legend.Title = doc.LegendTitle;
        ScaleEditor.Scale = doc.Scale;
        RibbonContoursToggle.IsChecked = doc.Viewport.ShowContours;
        UpdateStatsStatus();
    }

    private void OnGeometryBuildCompleted(ShellDocument doc)
    {
        if (ReferenceEquals(doc, _activeViewportDocument))
        {
            UpdateStatsStatus();
        }
    }

    private void UpdateStatsStatus()
    {
        if (_activeViewportDocument is not { } doc)
        {
            return;
        }

        var stats = doc.Viewport.GetStatistics();
        StatsStatus.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{doc.Title}: {stats.TriangleCount:N0} tris / {stats.LastGeometryBuildTime.TotalMilliseconds:N0} ms");
    }

    private void OnProbePicked(object? sender, ProbePickedEventArgs e)
    {
        var label = ViewportStatic.ProbeLabelFormatter?.Invoke(e.Result) ?? e.Result.ToString();
        _logBuffer.Append(LogLevel.Info, $"Probe: {label} @ ({e.Result.X:0.0}, {e.Result.Y:0.0}, {e.Result.Z:0.0})");
        ReplConsole.AppendOutput($"Probe {label}");
    }

    // ================= In-Document & Ribbon View Controls =================

    private void OnPickModeChanged(object sender, RoutedEventArgs e)
    {
        if (ViewportStatic is null)
        {
            return;
        }

        ViewportStatic.PickMode = true switch
        {
            _ when PickPartRadio.IsChecked == true => ViewportPickMode.Part,
            _ when PickFaceRadio.IsChecked == true => ViewportPickMode.Face,
            _ when PickNodeRadio.IsChecked == true => ViewportPickMode.Node,
            _ when PickProbeRadio.IsChecked == true => ViewportPickMode.Probe,
            _ => ViewportPickMode.None,
        };
    }

    private void OnPickPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string mode })
        {
            return;
        }

        ActivateContentById("Shell.Doc.Static");
        switch (mode)
        {
            case "Part":
                PickPartRadio.IsChecked = true;
                break;
            case "Probe":
                PickProbeRadio.IsChecked = true;
                break;
        }
    }

    private void OnClearSelection(object sender, RoutedEventArgs e)
    {
        foreach (var doc in _documents)
        {
            doc.Viewport.Selection.Clear();
        }
    }

    private void OnFitStatic(object sender, RoutedEventArgs e) => ViewportStatic.FitToView();

    private void OnFitTransient(object sender, RoutedEventArgs e) => ViewportTransient.FitToView();

    private void OnFitActiveClick(object sender, RoutedEventArgs e) =>
        (_activeViewportDocument?.Viewport ?? ViewportStatic).FitToView();

    private void OnSectionToggleChanged(object sender, RoutedEventArgs e)
    {
        if (ViewportStatic is null)
        {
            return;
        }

        var enabled = RibbonSectionToggle.IsChecked == true;
        _sectionPlane.OriginX = SectionOffsetSlider.Value;
        ViewportStatic.SectionPlane = enabled ? _sectionPlane : null;
    }

    private void OnSectionOffsetChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        _sectionPlane.OriginX = e.NewValue;
    }

    private void OnContoursToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_activeViewportDocument is { } doc && RibbonContoursToggle.IsChecked is { } enabled)
        {
            doc.Viewport.ShowContours = enabled;
        }
    }

    private void OnPlaybackFrameChanged(object sender, RoutedPropertyChangedEventArgs<int> e)
    {
        if (_transientFrames is null || e.NewValue < 0 || e.NewValue >= _transientFrames.Length)
        {
            return;
        }

        var t = ShellScenes.TransientDuration * e.NewValue / (ShellScenes.TransientFrameCount - 1);
        Playback.FrameLabel = $"t = {t:0.00} s";
        _transientPlate.Displacements = _transientFrames[e.NewValue];
    }

    // ================= CommandConsole REPL =================

    private void InitializeReplConsole()
    {
        ReplConsole.Suggestions =
        [
            "help",
            "status",
            "solve",
            "stop",
            "fit",
            "load ",
            "pick part",
            "pick probe",
            "section on",
            "section off",
            "theme dark",
            "theme light",
            "clear",
        ];

        ReplConsole.AppendInfo("Engineering REPL ready. Type 'help' for study commands (Tab completes).");
    }

    private async void OnReplCommandSubmitted(object? sender, CommandSubmittedEventArgs e)
    {
        try
        {
            await ExecuteReplCommandAsync(e.Command);
        }
        catch (Exception ex)
        {
            ReplConsole.AppendError($"Command failed: {ex.Message}");
            _logBuffer.Append(LogLevel.Error, $"REPL command failed: {ex.Message}");
        }
    }

    internal async Task ExecuteReplCommandAsync(string commandText)
    {
        var raw = commandText.Trim();
        var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return;
        }

        switch (parts[0].ToLowerInvariant())
        {
            case "help":
                ReplConsole.AppendInfo("Commands: status | solve | stop | fit | load <MPa> | pick <none|part|face|node|probe> | section <on|off> | theme <dark|light> | clear");
                break;

            case "status":
                ReplConsole.AppendOutput(FormattableString.Invariant(
                    $"Study={StudyNameBox.Text} | Material={SetupView.SelectedMaterialName} | Load={_lastSolvedStress:0.#} MPa | Peakσ={ResultsView.PeakVonMises:0.0} MPa | MinSF={FormatSafetyFactor(ResultsView.MinSafetyFactor)}"));
                break;

            case "solve":
                ReplConsole.AppendInfo("Starting solver...");
                await RunStudySolveAsync();
                break;

            case "stop":
                _solveCts?.Cancel();
                ReplConsole.AppendWarning("Solve cancellation requested.");
                break;

            case "fit":
                (_activeViewportDocument?.Viewport ?? ViewportStatic).FitToView();
                ReplConsole.AppendOutput("Camera fit to active model.");
                break;

            case "load" when parts.Length >= 2 &&
                           double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var mpa) &&
                           double.IsFinite(mpa) && mpa > 0:
                SetupView.SetNominalStress(mpa);
                MarkDownstreamStale();
                ReplConsole.AppendOutput(FormattableString.Invariant($"Nominal load set to {SetupView.NominalStress:0.#} MPa (run 'solve' to update)."));
                break;

            case "load":
                ReplConsole.AppendError("Usage: load <positive finite MPa> (e.g. 'load 150').");
                break;

            case "pick" when parts.Length >= 2:
                ApplyReplPickMode(parts[1]);
                break;

            case "section" when parts.Length >= 2 &&
                              (string.Equals(parts[1], "on", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(parts[1], "off", StringComparison.OrdinalIgnoreCase)):
                RibbonSectionToggle.IsChecked = string.Equals(parts[1], "on", StringComparison.OrdinalIgnoreCase);
                ReplConsole.AppendOutput($"Section cut {(RibbonSectionToggle.IsChecked == true ? "enabled" : "disabled")}.");
                break;

            case "section":
                ReplConsole.AppendError("Usage: section <on|off>.");
                break;

            case "theme" when parts.Length >= 2 &&
                            (string.Equals(parts[1], "light", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(parts[1], "dark", StringComparison.OrdinalIgnoreCase)):
                ThemeManager.SetTheme(string.Equals(parts[1], "light", StringComparison.OrdinalIgnoreCase)
                    ? WorkbenchThemeVariant.Light
                    : WorkbenchThemeVariant.Dark);
                ReplConsole.AppendOutput($"Theme switched to {ThemeManager.CurrentTheme}.");
                break;

            case "theme":
                ReplConsole.AppendError("Usage: theme <dark|light>.");
                break;

            case "clear":
                ReplConsole.Clear();
                break;

            default:
                ReplConsole.AppendError($"Unknown or incomplete command: '{raw}'. Type 'help'.");
                break;
        }
    }

    private void ApplyReplPickMode(string modeName)
    {
        switch (modeName.ToLowerInvariant())
        {
            case "none":
                PickNoneRadio.IsChecked = true;
                break;
            case "part":
                PickPartRadio.IsChecked = true;
                break;
            case "face":
                PickFaceRadio.IsChecked = true;
                break;
            case "node":
                PickNodeRadio.IsChecked = true;
                break;
            case "probe":
                PickProbeRadio.IsChecked = true;
                break;
            default:
                ReplConsole.AppendError($"Invalid pick mode '{modeName}'. Use none|part|face|node|probe.");
                return;
        }

        ReplConsole.AppendOutput($"PickMode = {ViewportStatic.PickMode}.");
    }

    // ================= AI Assistant Chat =================

    private void InitializeAssistantChat()
    {
        AssistantChat.Suggestions =
        [
            "Check critical safety margin",
            "Explain hole stress concentration",
            "Recommend next load step",
        ];
    }

    private async void OnAssistantMessageSubmitted(object? sender, AgentMessageSubmittedEventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        _chatCts?.Cancel();
        using var cts = new CancellationTokenSource();
        _chatCts = cts;
        var token = cts.Token;

        AgentToolCall? tool = null;
        AgentChatMessage? reply = null;

        try
        {
            AssistantChat.IsBusy = true;
            AssistantChat.BusyText = "Inspecting study telemetry...";

            tool = new AgentToolCall(
                "query_study_state",
                AgentToolCallStatus.Running,
                arguments: FormattableString.Invariant($"{{\"load_mpa\":{SetupView.NominalStress:0.#}}}"));

            reply = new AgentChatMessage(AgentChatRole.Assistant, string.Empty) { IsStreaming = true };
            reply.ToolCalls.Add(tool);
            AssistantChat.Messages?.Add(reply);

            await Task.Delay(220, token);
            var sfText = FormatSafetyFactor(ResultsView.MinSafetyFactor);
            tool.Result = FormattableString.Invariant(
                $"peak_vm={ResultsView.PeakVonMises:0.0} MPa, min_sf={sfText}, material={SetupView.SelectedMaterialName}");
            tool.Status = AgentToolCallStatus.Succeeded;

            var summary = !double.IsFinite(ResultsView.MinSafetyFactor)
                ? "No active load cases are currently enabled in Results Matrix."
                : ResultsView.MinSafetyFactor < 1.25
                    ? $"Peak von Mises stress is {ResultsView.PeakVonMises:0.0} MPa (Min Safety Factor {sfText} < 1.25 threshold). " +
                      "Consider switching to Titanium Ti-6Al-4V or lowering nominal load in Study Setup."
                    : $"All active load cases meet the margin criteria (Peak {ResultsView.PeakVonMises:0.0} MPa, Min Safety Factor {sfText}).";

            foreach (var chunk in summary.Chunk(32))
            {
                await Task.Delay(45, token);
                reply.AppendDelta(new string(chunk));
            }
        }
        catch (OperationCanceledException)
        {
            if (tool is { Status: AgentToolCallStatus.Running })
            {
                tool.Status = AgentToolCallStatus.Failed;
                tool.Result = "Cancelled";
            }

            if (!_isClosing)
            {
                reply?.AppendDelta("\n[Cancelled]");
            }
        }
        catch (Exception ex)
        {
            if (tool is { Status: AgentToolCallStatus.Running })
            {
                tool.Status = AgentToolCallStatus.Failed;
                tool.Result = ex.Message;
            }

            if (!_isClosing)
            {
                reply?.AppendDelta($"\n[Error: {ex.Message}]");
            }

            _logBuffer.Append(LogLevel.Error, $"Assistant response failed: {ex.Message}");
        }
        finally
        {
            if (reply is not null)
            {
                reply.IsStreaming = false;
            }

            if (ReferenceEquals(_chatCts, cts))
            {
                _chatCts = null;
                if (!_isClosing)
                {
                    AssistantChat.IsBusy = false;
                }
            }
        }
    }

    private void OnAssistantCancelRequested(object sender, RoutedEventArgs e) => _chatCts?.Cancel();

    // ================= Shell Chrome, Layout, Themes =================

    private void OnStudyNameCommitted(object sender, RoutedEventArgs e)
    {
        var name = string.IsNullOrWhiteSpace(StudyNameBox.Text) ? "Untitled_Study" : StudyNameBox.Text.Trim();
        StudyNameBox.Text = name;
        _logBuffer.Append(LogLevel.Info, $"Study renamed to '{name}'.");
        if (IsLoaded && !_isClosing)
        {
            Toasts.Show($"Study renamed to '{name}'.", ToastLevel.Info);
        }
    }

    private void OnSaveLayout(object sender, RoutedEventArgs e)
    {
        DockLayout.Save(Dock, LayoutPath);
        _logBuffer.Append(LogLevel.Info, $"Layout saved: {LayoutPath}");
        StatusMessage.Text = "Layout saved";
        Toasts.Show("Workspace layout saved.", ToastLevel.Success);
    }

    private void OnLoadLayout(object sender, RoutedEventArgs e)
    {
        if (DockLayout.Load(Dock, LayoutPath, ResolveContent))
        {
            _logBuffer.Append(LogLevel.Info, "Restored saved layout.");
            StatusMessage.Text = "Layout restored";
            Toasts.Show("Restored saved layout.", ToastLevel.Info);
        }
        else
        {
            _logBuffer.Append(LogLevel.Warning, "No saved layout found (run Save Layout first).");
            StatusMessage.Text = "No saved layout found";
            Toasts.Show("No saved layout found.", ToastLevel.Warning);
        }
    }

    private void OnResetLayout(object sender, RoutedEventArgs e)
    {
        if (_defaultLayout is not null)
        {
            DockLayout.LoadFromString(Dock, _defaultLayout, ResolveContent);
            _logBuffer.Append(LogLevel.Info, "Reset to default layout.");
            StatusMessage.Text = "Reset to default layout";
        }
    }

    private void OnExitClick(object sender, RoutedEventArgs e) => Close();

    private void OnShowToolWindow(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string contentId })
        {
            return;
        }

        ActivateContentById(contentId);
    }

    private object? ResolveContent(string contentId) => _contentMap.GetValueOrDefault(contentId);

    private void OnToggleThemeClick(object sender, RoutedEventArgs e)
    {
        var next = ThemeManager.CurrentTheme == WorkbenchThemeVariant.Dark
            ? WorkbenchThemeVariant.Light
            : WorkbenchThemeVariant.Dark;
        ThemeManager.SetTheme(next);
    }

    private void OnAccentPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string hex })
        {
            return;
        }

        if (string.Equals(hex, "default", StringComparison.OrdinalIgnoreCase))
        {
            ThemeManager.ResetAccent();
        }
        else
        {
            ThemeManager.SetAccent((Color)ColorConverter.ConvertFromString(hex));
        }
    }
}
