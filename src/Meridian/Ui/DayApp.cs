using System.Globalization;
using Meridian.Services;

namespace Meridian.Ui;

/// <summary>The time, a month to look dates up in, and what the shell has said.</summary>
public sealed partial class DayApp(Shell shell) : PanelApp(shell, PanelKind.Day)
{
    private DateOnly _month = FirstOf(DateOnly.FromDateTime(DateTime.Now));
    private DateOnly? _picked;

    public override float Width => 340;

    public override float Height => 508 + (Shell.Countdowns.Count * 40) + (Shell.Notices.Count > 0 ? 160 : 0);

    protected override bool FitsContent => true;

    private static DateOnly FirstOf(DateOnly day) => new(day.Year, day.Month, 1);

    protected override void Body()
    {
        Theme theme = Colors;
        DateTime now = DateTime.Now;
        RenderAt(Now + (Shell.Countdowns.Count > 0 ? 1.002 : 60.01 - now.Second) - (now.Millisecond / 1000.0));
        using (Column().FillWidth().Pad(20).Gap(16))
        {
            using (Column().FillWidth())
            {
                Text($"{now:t}").Font(Skin.Figures).Display().LineHeight(1.1f);
                Text($"{now:D}").Muted().Wrap();
            }

            Month(theme, DateOnly.FromDateTime(now));
            Divider();
            Timers(theme);
            if (Shell.Notices.Count > 0)
            {
                Divider();
                Notices(theme);
            }
        }
    }

    private void Month(Theme theme, DateOnly today)
    {
        using (Column().FillWidth().Gap(4))
        {
            using (Row().FillWidth().ItemsCenter())
            {
                Text($"{_month:Y}").Lead().Grow();
                if (_month != FirstOf(today))
                {
                    Button("Today", TodayCommand, ButtonKind.Ghost);
                }

                MarkButton(Marks.Left, "Month before", MoveCommand(-1));
                MarkButton(Marks.Right, "Month after", MoveCommand(1));
            }

            DateTimeFormatInfo format = CultureInfo.CurrentCulture.DateTimeFormat;
            int first = (int)format.FirstDayOfWeek;
            DateOnly shown = _month.AddDays(-(((int)_month.DayOfWeek - first + 7) % 7));
            using (Grid(label: "Days").FillWidth().Columns(7))
            {
                for (int i = 0; i < 7; i++)
                {
                    Text(format.ShortestDayNames[(first + i) % 7], id: i + 1).Caption().Muted().TextAlign(TextAlign.Center).Height(24);
                }

                for (int i = 0; i < 42; i++)
                {
                    Day(theme, shown.AddDays(i), today);
                }
            }

            if (_picked is { } picked)
            {
                Distance(picked, today);
            }
        }
    }

    private void Day(Theme theme, DateOnly day, DateOnly today)
    {
        bool isToday = day == today, isPicked = day == _picked;
        ColorF ink = isToday ? theme.OnAccent : day.Month == _month.Month ? theme.Text : theme.MutedText;
        using (Column(id: 100 + day.DayNumber).Height(36).FillWidth().Center().Radius(Skin.Control)
            .Fill(isToday ? theme.Accent : isPicked ? theme.Selection : ColorF.Transparent)
            .HoverFill(isToday ? theme.Accent : theme.Hover).PressedFill(isToday ? theme.Accent : theme.Pressed)
            .OnClick(PickCommand(day.DayNumber)).Role(Role.Button).Selected(isPicked).RingsFocus())
        {
            Text($"{day.Day}").Font(Skin.Figures).TextColor(ink);
        }
    }

    private void Distance(DateOnly picked, DateOnly today)
    {
        int days = picked.DayNumber - today.DayNumber;
        int week = ISOWeek.GetWeekOfYear(picked.ToDateTime(TimeOnly.MinValue));
        switch (days)
        {
            case 0:
                Text($"Today, week {week}").Small().Muted().PadTop(8);
                break;
            case 1:
                Text($"Tomorrow, week {week}").Small().Muted().PadTop(8);
                break;
            case -1:
                Text($"Yesterday, week {week}").Small().Muted().PadTop(8);
                break;
            case > 0:
                Text($"{picked:dddd d MMMM}, week {week}, in {days} days").Small().Muted().PadTop(8);
                break;
            default:
                Text($"{picked:dddd d MMMM}, week {week}, {-days} days ago").Small().Muted().PadTop(8);
                break;
        }
    }

    [Command]
    private void Move(int months) => _month = _month.AddMonths(months);

    [Command]
    private void Today()
    {
        _month = FirstOf(DateOnly.FromDateTime(DateTime.Now));
        _picked = null;
    }

    [Command]
    private void Pick(int number)
    {
        var day = DateOnly.FromDayNumber(number);
        _picked = _picked == day ? null : day;
    }

    private static readonly int[] s_minutes = [5, 10, 25, 60];

    private void Timers(Theme theme)
    {
        using (Column(label: "Timers").FillWidth().Gap(8))
        {
            Text("Timer");
            foreach (Countdown timer in Shell.Countdowns)
            {
                using (Row(id: timer.Id).FillWidth().Height(32).Gap(8).ItemsCenter())
                {
                    Text(timer.Shown).Font(Skin.Figures).Lead().MinWidth(64);
                    if (timer.Name.Length > 0)
                    {
                        Text(timer.Name).Small().Muted().Ellipsis().Grow().MinWidth(0);
                    }
                    else
                    {
                        Text($"of {Countdown.Say(timer.Length)}").Small().Muted().Grow();
                    }

                    MarkButton(Marks.Close, "Stop this timer", StopCommand(timer.Id));
                }
            }

            using (Row().FillWidth().Gap(8))
            {
                foreach (int minutes in s_minutes)
                {
                    using (Row(id: minutes, label: $"Start a timer of {minutes} minutes").Share().Height(32).Center().Tile(theme, false)
                        .OnClick(StartTimerCommand(minutes)).Role(Role.Button).RingsFocus())
                    {
                        Text($"{minutes} min").Small();
                    }
                }
            }
        }
    }

    [Command]
    private void StartTimer(int minutes) => Shell.StartTimer(TimeSpan.FromMinutes(minutes), "");

    [Command]
    private void Stop(long id) => Shell.StopTimer(id);

    private void Notices(Theme theme)
    {
        using (Row().FillWidth().ItemsCenter())
        {
            Text("Notices").Grow();
            Button("Clear", ClearCommand, ButtonKind.Ghost);
        }

        using (Column(label: "Notices").FillWidth().Gap(12).MaxHeight(180).ScrollY())
        {
            foreach (Notice notice in Shell.Notices)
            {
                using (Column(id: notice.Id).FillWidth().Gap(2).KeepSize())
                {
                    using (Row().FillWidth().Gap(8).ItemsBaseline())
                    {
                        Text(notice.Title).Small().Grow().Wrap();
                        Text($"{notice.At:t}").Font(Skin.Figures).Caption().Muted();
                    }

                    Text(notice.Text).Small().Muted().Wrap();
                }
            }
        }
    }

    [Command]
    private void Clear() => Shell.Notices.Clear();
}
