using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Freddie.Audio;
using Freddie.Dsp;
using Freddie.Localization;
using static Freddie.App.DialogControls;

namespace Freddie.App;

// Owns the controls and event subscriptions for one dialog. Remember the
// initial selections after driver fallbacks and channel suggestions, so
// changing just the preset directory never restarts an audio stream.
sealed class AudioForm
{
    readonly record struct Indices(int Driver, int Size, int Rate, int Input, int Left, int Right,
        int Quality, int Processing, WasapiMode Mode);

    static readonly int[] Factors = [0, 1, 2, 4, 8];
    readonly Ports ports;
    readonly AudioSelection saved;
    readonly bool routingChosen;
    readonly ComboBox driver = Combo("Driver"), mode = Combo("WasapiMode");
    readonly ComboBox size = Combo("BufferSize"), rate = Combo("SampleRate"), quality = Combo("Oversampling");
    readonly ComboBox processing = Combo("Processing"), instrument = Combo("Instrument");
    readonly ComboBox left = Combo("Output1"), right = Combo("Output2");
    readonly StackPanel modeField;
    readonly TextBlock summary = Label(""), note = Label("");
    readonly Indices original;
    int[] sizes = [], rates = [];
    bool populating;

    public event Action? Changed;
    AudioProfile Profile => ports.Profiles[driver.SelectedIndex];
    WasapiMode Mode => Profile.Name == AudioConfig.Windows ? (WasapiMode)mode.SelectedIndex : WasapiMode.Shared;
    AudioRouting Routing => new(Profile, Mode, instrument.SelectedIndex, left.SelectedIndex, right.SelectedIndex);
    Indices Values => new(driver.SelectedIndex, size.SelectedIndex, rate.SelectedIndex, instrument.SelectedIndex,
        left.SelectedIndex, right.SelectedIndex, quality.SelectedIndex, processing.SelectedIndex, Mode);
    public bool Modified => original != Values;

    public AudioForm(Ports ports, AudioSelection saved, bool routingChosen)
    {
        this.ports = ports;
        this.saved = saved;
        this.routingChosen = routingChosen;
        var audio = saved.Audio;
        modeField = Field(Locale.Get("audio.mode"), mode);
        mode.ItemsSource = new[] { Locale.Get("audio.shared"), Locale.Get("audio.exclusive") };
        mode.SelectedIndex = (int)audio.Mode;
        quality.ItemsSource = new[] { Locale.Get("audio.auto"), Locale.Get("audio.off"), Locale.Get("audio.twoTimes"), Locale.Get("audio.fourTimes"), Locale.Get("audio.eightTimes") };
        quality.SelectedIndex = Array.IndexOf(Factors, audio.Oversampling);
        processing.ItemsSource = new[] { Locale.Get("audio.auto"), Locale.Get("audio.singleThread"), Locale.Get("audio.multicore") };
        processing.SelectedIndex = (int)audio.Processing;
        ToolTip.SetTip(processing, Locale.Get("audio.processingHint"));
        summary.Foreground = new SolidColorBrush(Color.Parse("#FFBA71"));
        note.FontSize = 13;
        note.Foreground = new SolidColorBrush(Color.Parse("#BCBEC2"));
        var profiles = ports.Profiles;
        driver.ItemsSource = profiles.Select(p => p.Name switch
        {
            AudioConfig.PipeWire => Locale.Get("driver.pipeWire"),
            AudioConfig.Windows => Locale.Get("driver.windows"),
            AudioConfig.Mac => Locale.Get("driver.mac"),
            _ => p.Name
        }).ToArray();
        driver.SelectedIndex = Math.Max(0, Array.FindIndex(profiles, p => p.Name == audio.Driver));
        driver.IsEnabled = profiles.Length > 1;
        Populate();
        original = Values;
        mode.SelectionChanged += (_, _) => ModeChanged();
        driver.SelectionChanged += (_, _) => { if (driver.SelectedIndex >= 0) Populate(); };
        foreach (var control in new[] { size, rate, quality, processing, instrument, left, right })
            control.SelectionChanged += (_, _) => NotifyChanged();
    }

    static ComboBox Combo(string name) => new() { Name = name, HorizontalAlignment = HorizontalAlignment.Stretch, MaxWidth = 508 };
    static StackPanel Field(string title, Control control)
    {
        var field = new StackPanel { Spacing = 5 };
        field.Children.Add(Label(title));
        field.Children.Add(control);
        return field;
    }

    public void AddTo(StackPanel body)
    {
        var driverRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        driverRow.Children.Add(Field(Locale.Get("audio.driver"), driver));
        modeField.Width = 122;
        modeField.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(modeField, 1);
        driverRow.Children.Add(modeField);
        var processingField = Field(Locale.Get("audio.processing"), processing);
        processingField.Width = 151;
        processingField.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(processingField, 2);
        driverRow.Children.Add(processingField);
        body.Children.Add(driverRow);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,12,*,12,*") };
        row.Children.Add(Field(Locale.Get("audio.bufferSize"), size));
        var second = Field(Locale.Get("audio.sampleRate"), rate);
        Grid.SetColumn(second, 2); row.Children.Add(second);
        var third = Field(Locale.Get("audio.oversampling"), quality);
        Grid.SetColumn(third, 4); row.Children.Add(third);
        body.Children.Add(row);
        body.Children.Add(summary);
        body.Children.Add(Field(Locale.Get("audio.instrument"), instrument));
        body.Children.Add(Field(Locale.Get("audio.output1"), left));
        body.Children.Add(Field(Locale.Get("audio.output2"), right));
        body.Children.Add(note);
    }

    void NotifyChanged()
    {
        if (!populating)
            Changed?.Invoke();
    }

    void ModeChanged()
    {
        if (populating || size.SelectedIndex < 0) return;
        populating = true;
        SizeOptions(sizes[size.SelectedIndex]);
        populating = false;
        NotifyChanged();
    }

    static void Options(ComboBox box, string[] labels, string? selected)
    {
        box.ItemsSource = new[] { Locale.Get("audio.unconnected") }.Concat(labels).ToArray();
        box.SelectedIndex = Array.IndexOf(labels, selected) + 1;
    }

    void SizeOptions(int selected)
    {
        size.ItemsSource = sizes.Select(n => n != 0 ? Locale.Format("audio.samples", n) : Routing.Shared ? Locale.Get("audio.lowest") :
            Profile.Preferred > 0 ? Locale.Format("audio.defaultSize", Profile.Preferred) : Locale.Get("audio.default")).ToArray();
        size.SelectedIndex = Math.Max(0, Array.IndexOf(sizes, selected));
    }

    void Populate()
    {
        populating = true;
        var audio = saved.Audio;
        bool jack = Profile.Name == AudioConfig.PipeWire;
        sizes = [0, .. Profile.Sizes];
        rates = jack ? [ports.Rate] : AudioConfig.Rates;
        modeField.IsVisible = Profile.Name == AudioConfig.Windows;
        SizeOptions(Routing.Shared && audio.Driver != Profile.Name ? 0 : audio.Frames);
        rate.ItemsSource = rates.Select(n => Locale.Format("audio.rate", n)).ToArray();
        rate.SelectedIndex = Math.Max(0, Array.IndexOf(rates, audio.Rate));
        rate.IsEnabled = !jack;
        Options(instrument, Profile.Inputs, saved.Input);
        var (a, b) = AudioRouting.Outputs(Profile, saved.Outputs, routingChosen);
        Options(left, Profile.Outputs, a);
        Options(right, Profile.Outputs, b);
        if (Routing.Shared && !routingChosen)
        {
            int index = Array.IndexOf(rates, Routing.OutputRate);
            if (index >= 0) rate.SelectedIndex = index;
        }
        populating = false;
        NotifyChanged();
    }

    AudioConfig Config => new(Profile.Name, sizes[size.SelectedIndex], rates[rate.SelectedIndex],
        Mode, Factors[quality.SelectedIndex], (ProcessingMode)processing.SelectedIndex) { Analog = saved.Audio.Analog };

    public void Refresh(Button apply, bool start, bool playing, AudioStats stats)
    {
        if (size.SelectedIndex < 0 || rate.SelectedIndex < 0 || quality.SelectedIndex < 0) return;
        var audio = Config;
        int factor = Oversampling.Resolve(audio.Rate, audio.Oversampling);
        summary.Text = AudioStatus.Summary(audio.Rate, factor, ports.Rate, playing ? stats : null);
        if (!start) apply.Content = playing && Modified ? Locale.Get("audio.restart") : Locale.Get("action.apply");
        apply.IsEnabled = Routing.CanApply(start, Modified, playing);
        note.Text = Routing.Warning(apply.IsEnabled, audio.Rate, audio.Processing, Environment.ProcessorCount);
        note.IsVisible = note.Text.Length > 0;
    }

    public AudioSelection Selection(string folder)
    {
        var outputs = new[] { left, right }.Where(x => x.SelectedIndex > 0).Select(x => (string)x.SelectedItem!).Distinct().ToArray();
        var input = instrument.SelectedIndex > 0 ? (string?)instrument.SelectedItem : null;
        return new(Config, input, outputs, folder);
    }
}
