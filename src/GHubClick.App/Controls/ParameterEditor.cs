using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GHubClick.App.Services;
using GHubClick.Core.Color;
using GHubClick.Core.Effects;

namespace GHubClick.App.Controls;

/// <summary>Construit automatiquement les réglages d'un effet à partir de la définition de ses paramètres.</summary>
public sealed class ParameterEditor : StackPanel
{
    private EffectDescriptor? _descriptor;
    private Dictionary<string, string> _values = new();

    /// <summary>Déclenché après chaque modification (clé, valeur).</summary>
    public event Action<string, string>? ValueChanged;

    public Dictionary<string, string> Values => _values;

    public void Load(EffectDescriptor descriptor, Dictionary<string, string> values)
    {
        _descriptor = descriptor;
        _values = new Dictionary<string, string>(values);
        foreach (var p in descriptor.Parameters)
            _values[p.Key] = p.Sanitize(_values.TryGetValue(p.Key, out var v) ? v : null);
        Rebuild();
    }

    private void Set(string key, string value)
    {
        _values[key] = value;
        ValueChanged?.Invoke(key, value);
    }

    private void Rebuild()
    {
        Children.Clear();
        if (_descriptor is null) return;
        if (_descriptor.Parameters.Count == 0)
        {
            Children.Add(Ui.Caption("Cet effet n'a pas de réglage.", "Dim"));
            return;
        }
        foreach (var p in _descriptor.Parameters)
        {
            string value = _values[p.Key];
            switch (p.Kind)
            {
                case ParameterKind.Color:
                    {
                        Children.Add(Ui.Caption(p.Label));
                        var b = new ColorButton(RgbColor.ParseHex(value));
                        string key = p.Key;
                        b.ColorChanged += c => Set(key, c.ToHex());
                        Children.Add(b);
                        break;
                    }
                case ParameterKind.Gradient:
                    {
                        Children.Add(Ui.Caption(p.Label));
                        var g = new GradientEditor(value);
                        string key = p.Key;
                        g.GradientChanged += v => Set(key, v);
                        Children.Add(g);
                        break;
                    }
                case ParameterKind.Number:
                    {
                        var header = new DockPanel();
                        var label = Ui.Caption(p.Label);
                        var valueText = Ui.Caption(Format(p, value));
                        DockPanel.SetDock(valueText, Dock.Right);
                        header.Children.Add(valueText);
                        header.Children.Add(label);
                        Children.Add(header);
                        var slider = new Slider
                        {
                            Minimum = p.Min,
                            Maximum = p.Max,
                            Value = double.Parse(value, CultureInfo.InvariantCulture),
                            SmallChange = p.Step,
                            LargeChange = (p.Max - p.Min) / 10,
                            TickFrequency = p.Step,
                            IsSnapToTickEnabled = p.Step >= 1,
                        };
                        string key = p.Key;
                        slider.ValueChanged += (_, e) =>
                        {
                            double rounded = Math.Round(e.NewValue / p.Step) * p.Step;
                            string v = rounded.ToString("0.####", CultureInfo.InvariantCulture);
                            valueText.Text = Format(p, v);
                            Set(key, v);
                        };
                        Children.Add(slider);
                        break;
                    }
                case ParameterKind.Choice:
                    {
                        Children.Add(Ui.Caption(p.Label));
                        var combo = new ComboBox { MinWidth = 200, HorizontalAlignment = HorizontalAlignment.Left };
                        foreach (var c in p.Choices) combo.Items.Add(new ComboBoxItem { Content = c.Label, Tag = c.Value });
                        combo.SelectedIndex = Math.Max(0, p.Choices.ToList().FindIndex(c => c.Value == value));
                        string key = p.Key;
                        combo.SelectionChanged += (_, _) =>
                        {
                            if (combo.SelectedItem is ComboBoxItem item) Set(key, (string)item.Tag);
                        };
                        Children.Add(combo);
                        break;
                    }
                case ParameterKind.Toggle:
                    {
                        string key = p.Key;
                        var sw = Ui.Switch(p.Label, value == "true", on => Set(key, on ? "true" : "false"));
                        sw.Margin = new Thickness(0, 10, 0, 2);
                        Children.Add(sw);
                        break;
                    }
                case ParameterKind.Animation:
                    {
                        Children.Add(Ui.Caption(p.Label));
                        var combo = new ComboBox { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
                        var all = AppServices.Instance.Animations.All;
                        foreach (var a in all) combo.Items.Add(new ComboBoxItem { Content = a.Name, Tag = a.Id });
                        int idx = all.ToList().FindIndex(a => a.Id == value);
                        string key = p.Key;
                        combo.SelectionChanged += (_, _) =>
                        {
                            if (combo.SelectedItem is ComboBoxItem item) Set(key, (string)item.Tag);
                        };
                        if (idx >= 0) combo.SelectedIndex = idx;
                        else if (all.Count > 0) combo.SelectedIndex = 0;
                        if (all.Count == 0) Children.Add(Ui.Caption("Aucune animation : créez-en une dans le Créateur d'animations.", "Dim"));
                        Children.Add(combo);
                        break;
                    }
            }
        }
    }

    private static string Format(ParameterDefinition p, string raw)
    {
        double v = double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
        string text = p.Step >= 1 ? v.ToString("0", CultureInfo.CurrentCulture)
            : (p.Max <= 1 && p.Min >= 0 && p.Unit.Length == 0 ? (v * 100).ToString("0", CultureInfo.CurrentCulture) + " %" : v.ToString("0.##", CultureInfo.CurrentCulture));
        return p.Unit.Length > 0 ? text + " " + p.Unit : text;
    }
}
