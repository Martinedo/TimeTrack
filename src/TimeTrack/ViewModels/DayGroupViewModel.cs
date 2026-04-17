using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

public class DayGroupViewModel : ViewModelBase
{
    public DateTime Date { get; }
    public string Header { get; }
    public string TotalText { get; }

    public ObservableCollection<EntryRowViewModel> Rows { get; }

    private bool _isExpanded = true;
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public DayGroupViewModel(DateTime date, IEnumerable<EntryRowViewModel> rows)
    {
        Date = date.Date;
        Rows = new ObservableCollection<EntryRowViewModel>(rows);

        var total = TimeSpan.Zero;
        foreach (var r in Rows) total += r.Total;
        TotalText = TimeMath.FormatShort(total);

        Header = FormatHeader(Date);
    }

    private static string FormatHeader(DateTime localDate)
    {
        var today = DateTime.Today;
        if (localDate == today) return "Today";
        if (localDate == today.AddDays(-1)) return "Yesterday";
        return localDate.ToString("ddd, dd MMM");
    }
}
