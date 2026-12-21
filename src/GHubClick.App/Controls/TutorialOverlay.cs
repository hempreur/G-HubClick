using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace GHubClick.App.Controls;

/// <summary>Étape du tutoriel : section à ouvrir, élément à mettre en évidence, texte.</summary>
public sealed record TutorialStep(string Title, string Text, string? Navigate = null, Func<FrameworkElement?>? Target = null);

/// <summary>
/// Guide de premier lancement : assombrit la fenêtre en laissant visible l'élément expliqué,
/// affiche une bulle d'explication avec Précédent / Suivant / Passer. Échap = passer, flèches = naviguer.
/// </summary>
public sealed class TutorialOverlay : Grid
{
    private readonly IReadOnlyList<TutorialStep> _steps;
    private readonly Action<string> _navigate;
    private readonly Path _dim = new() { IsHitTestVisible = true };
    private readonly Border _ring = new() { BorderThickness = new Thickness(2.5), CornerRadius = new CornerRadius(12), IsHitTestVisible = false };
    private readonly Canvas _canvas = new();
    private readonly Border _card = new() { Width = 430, CornerRadius = new CornerRadius(16), Padding = new Thickness(24, 20, 24, 18), BorderThickness = new Thickness(1) };
    private readonly TextBlock _counter = new() { FontSize = 12, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _title = new() { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 8) };
    private readonly TextBlock _text = new() { FontSize = 13.5, TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
    private readonly StackPanel _dots = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 14) };
    private readonly Button _previous;
    private readonly Button _next;
    private readonly Button _skip;
    private int _index;

    public TutorialOverlay(IReadOnlyList<TutorialStep> steps, Action<string> navigate)
    {
        _steps = steps;
        _navigate = navigate;
        Focusable = true;
        Background = Brushes.Transparent;

        _dim.Fill = new SolidColorBrush(Color.FromArgb(0xA6, 0, 0, 0));
        _dim.MouseLeftButtonDown += (_, e) => e.Handled = true; // le reste de la fenêtre est inactif pendant le tutoriel
        Children.Add(_dim);
        Children.Add(_canvas);
        _ring.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        _ring.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 0, Opacity = 0.9, Color = Color.FromRgb(0, 229, 255) };
        _canvas.Children.Add(_ring);

        _card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        _card.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        _card.Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 0, Opacity = 0.6 };
        _counter.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        _title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        _text.SetResourceReference(TextBlock.ForegroundProperty, "TextDimBrush");

        _skip = new Button { Content = "Passer le tutoriel", ToolTip = "Fermer le tutoriel (Échap). Vous pourrez le revoir depuis les Paramètres." };
        _previous = new Button { Content = "‹ Précédent" };
        _next = new Button { Content = "Suivant ›" };
        _next.SetResourceReference(StyleProperty, "AccentButton");
        _skip.Click += (_, _) => Close(skipped: true);
        _previous.Click += (_, _) => Show(_index - 1);
        _next.Click += (_, _) => Next();

        var buttons = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(_skip, Dock.Left);
        DockPanel.SetDock(_next, Dock.Right);
        DockPanel.SetDock(_previous, Dock.Right);
        buttons.Children.Add(_skip);
        buttons.Children.Add(_next);
        buttons.Children.Add(_previous);

        var stack = new StackPanel();
        stack.Children.Add(_counter);
        stack.Children.Add(_title);
        stack.Children.Add(_text);
        stack.Children.Add(_dots);
        stack.Children.Add(buttons);
        _card.Child = stack;
        _canvas.Children.Add(_card);

        SizeChanged += (_, _) => Layout();
        KeyDown += OnKey;
        IsVisibleChanged += (_, _) => { if (IsVisible) Focus(); };
    }

    /// <summary>Fermeture : vrai si l'utilisateur a passé le tutoriel, faux s'il l'a terminé.</summary>
    public event Action<bool>? Closed;

    public int Index => _index;

    public void Start() => Show(0);

    public void Next()
    {
        if (_index >= _steps.Count - 1) Close(skipped: false);
        else Show(_index + 1);
    }

    public void Skip() => Close(skipped: true);

    private void Close(bool skipped)
    {
        Visibility = Visibility.Collapsed;
        Closed?.Invoke(skipped);
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Close(skipped: true); e.Handled = true; }
        else if (e.Key is Key.Right or Key.Enter) { Next(); e.Handled = true; }
        else if (e.Key == Key.Left && _index > 0) { Show(_index - 1); e.Handled = true; }
    }

    private void Show(int index)
    {
        _index = Math.Clamp(index, 0, _steps.Count - 1);
        var step = _steps[_index];
        if (step.Navigate != null) _navigate(step.Navigate);
        _counter.Text = _index == 0 ? "TUTORIEL" : $"ÉTAPE {_index} / {_steps.Count - 1}";
        _title.Text = step.Title;
        _text.Text = step.Text;
        _previous.Visibility = _index == 0 ? Visibility.Collapsed : Visibility.Visible;
        _next.Content = _index == _steps.Count - 1 ? "Terminer ✓" : (_index == 0 ? "Commencer ›" : "Suivant ›");
        _skip.Visibility = _index == _steps.Count - 1 ? Visibility.Hidden : Visibility.Visible;

        _dots.Children.Clear();
        for (int i = 0; i < _steps.Count; i++)
        {
            var dot = new Rectangle { Width = i == _index ? 20 : 7, Height = 7, RadiusX = 3.5, RadiusY = 3.5, Margin = new Thickness(0, 0, 5, 0) };
            dot.SetResourceReference(Shape.FillProperty, i <= _index ? "AccentBrush" : "LineBrush");
            _dots.Children.Add(dot);
        }

        // Mise en page après le changement de section (la cible peut dépendre de la page affichée).
        Dispatcher.BeginInvoke(new Action(Layout), System.Windows.Threading.DispatcherPriority.Loaded);
        _card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        Focus();
    }

    private void Layout()
    {
        if (ActualWidth <= 0 || _steps.Count == 0) return;
        var full = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
        var target = _steps[_index].Target?.Invoke();
        Rect? hole = null;
        if (target != null && target.IsVisible && target.ActualWidth > 0)
        {
            try
            {
                var r = target.TransformToVisual(this).TransformBounds(new Rect(target.RenderSize));
                r.Inflate(6, 6);
                hole = r;
            }
            catch (InvalidOperationException) { hole = null; }
        }

        if (hole is { } h)
        {
            _dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, new RectangleGeometry(h, 12, 12));
            _ring.Visibility = Visibility.Visible;
            _ring.Width = h.Width;
            _ring.Height = h.Height;
            Canvas.SetLeft(_ring, h.Left);
            Canvas.SetTop(_ring, h.Top);
            _ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0.45, 1, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
        }
        else
        {
            _dim.Data = full;
            _ring.Visibility = Visibility.Collapsed;
        }

        _card.Measure(new Size(_card.Width, double.PositiveInfinity));
        double cardH = _card.DesiredSize.Height;
        double left, top;
        if (hole is { } t)
        {
            // À droite de l'élément s'il y a la place, sinon en dessous.
            left = t.Right + 28;
            if (left + _card.Width > ActualWidth - 16) left = Math.Max(16, t.Left);
            top = left > t.Right ? t.Top + t.Height / 2 - cardH / 2 : t.Bottom + 20;
        }
        else
        {
            left = (ActualWidth - _card.Width) / 2;
            top = (ActualHeight - cardH) / 2;
        }
        Canvas.SetLeft(_card, Math.Clamp(left, 16, Math.Max(16, ActualWidth - _card.Width - 16)));
        Canvas.SetTop(_card, Math.Clamp(top, 16, Math.Max(16, ActualHeight - cardH - 16)));
    }
}
