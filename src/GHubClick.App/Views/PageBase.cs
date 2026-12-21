using System.Windows;
using System.Windows.Controls;
using GHubClick.App.Services;

namespace GHubClick.App.Views;

/// <summary>Page de l'application (construite en code pour rester légère).</summary>
public abstract class PageBase : UserControl
{
    protected AppServices S => AppServices.Instance;

    /// <summary>Appelée quand la page devient visible.</summary>
    public virtual void OnShown() { }

    /// <summary>Appelée quand la page est masquée : toute prévisualisation doit être retirée.</summary>
    public virtual void OnHidden() { }

    /// <summary>Appelée environ 30 fois par seconde lorsque la page est visible.</summary>
    public virtual void OnFrame() { }

    protected static StackPanel Header(string title, string subtitle)
    {
        var p = new StackPanel();
        var t = new TextBlock { Text = title };
        t.SetResourceReference(StyleProperty, "PageTitle");
        var s = new TextBlock { Text = subtitle };
        s.SetResourceReference(StyleProperty, "PageSubtitle");
        p.Children.Add(t);
        p.Children.Add(s);
        return p;
    }

    protected static Border Card(UIElement content, string? title = null, Thickness? margin = null)
    {
        var b = new Border { Margin = margin ?? new Thickness(0, 0, 14, 14) };
        b.SetResourceReference(StyleProperty, "Card");
        if (title is null)
        {
            b.Child = content;
            return b;
        }
        var stack = new StackPanel();
        var t = new TextBlock { Text = title };
        t.SetResourceReference(StyleProperty, "SectionTitle");
        stack.Children.Add(t);
        stack.Children.Add(content);
        b.Child = stack;
        return b;
    }

    protected static ScrollViewer Scroll(UIElement content)
        => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };

    /// <summary>Répartit des cartes sur deux colonnes de hauteur indépendante.</summary>
    protected static Grid TwoColumns(params UIElement[] items)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = new StackPanel();
        var right = new StackPanel();
        Grid.SetColumn(right, 1);
        for (int i = 0; i < items.Length; i++) (i % 2 == 0 ? left : right).Children.Add(items[i]);
        g.Children.Add(left);
        g.Children.Add(right);
        return g;
    }

    protected static WrapPanel Row(params UIElement[] items)
    {
        var w = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var i in items) w.Children.Add(i);
        return w;
    }
}
