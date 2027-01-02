using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using Avalonia.Media;
using OpenUtau.Core;
using OpenUtau.Core.Doc;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;

namespace OpenUtau.App.ViewModels {
    public partial class TrackColorViewModel : ViewModelBase {
        public ObservableCollection<TrackColor> TrackColors { get; } = new ObservableCollection<TrackColor>(ThemeManager.TrackColors);
        [Reactive] public partial int SelectedIndex { get; set; }
        [Reactive] public partial Color PickerColor { get; set; }

        [Reactive] public partial Color AccentColor { get; set; }
        [Reactive] public partial Color DarkColor { get; set; }
        [Reactive] public partial Color LightColor { get; set; }
        [Reactive] public partial Color CenterKey { get; set; }

        private readonly Guid trackId;
        private TrackDoc? CurrentTrack =>
            trackId != Guid.Empty && DocManager.Inst.ProjectDoc.TryGetTrack(trackId, out var td) ? td : null;

        public TrackColorViewModel(Guid trackId) {
            this.trackId = trackId;
            var tcolor = ThemeManager.GetTrackColor(CurrentTrack?.TrackColor);
            AccentColor = tcolor.AccentColor.Color;
            DarkColor = tcolor.AccentColorDark.Color;
            LightColor = tcolor.AccentColorLight.Color;
            CenterKey = tcolor.AccentColorCenterKey.Color;
            SelectedIndex = TrackColors.IndexOf(tcolor);
            PickerColor = AccentColor;

            this.WhenAnyValue(vm => vm.PickerColor)
                .Skip(1)
                .Subscribe(v => {
                    SelectedIndex = -1;
                    AccentColor = v;
                    DarkColor = ThemeManager.GetColorShade(v, -0.2);
                    LightColor = ThemeManager.GetColorShade(v, 0.4);
                    CenterKey = ThemeManager.GetColorShade(v, 0.6);
                });

            this.WhenAnyValue(vm => vm.SelectedIndex)
                .Skip(1)
                .Where(v => v > -1)
                .Subscribe(v => {
                    var selected = TrackColors[v];
                    AccentColor = selected.AccentColor.Color;
                    DarkColor = selected.AccentColorDark.Color;
                    LightColor = selected.AccentColorLight.Color;
                    CenterKey = selected.AccentColorCenterKey.Color;
                });
        }

        public void Finish() {
            var td = CurrentTrack;
            if (td == null) {
                return;
            }
            var tcolorName = SelectedIndex == -1
                ? $"Custom;{AccentColor};{DarkColor};{LightColor};{CenterKey}"
                : TrackColors[SelectedIndex].Name;
            if (tcolorName != td.TrackColor) {
                DocManager.Inst.StartUndoGroup("command.track.setting");
                DocManager.Inst.ExecuteCmd(new ChangeTrackColorCommand(trackId, tcolorName));
                DocManager.Inst.EndUndoGroup();
            }
        }
    }
}
