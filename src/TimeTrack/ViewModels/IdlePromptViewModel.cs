using System;
using TimeTrack.Services;

namespace TimeTrack.ViewModels;

public class IdlePromptViewModel : ViewModelBase
{
    public IdlePromptContext Context { get; }
    public string IdleText { get; }
    public string StartedAtText { get; }

    public IdlePromptViewModel(IdlePromptContext ctx)
    {
        Context = ctx;
        IdleText = "Idle for " + TimeMath.FormatShort(ctx.IdleDuration);
        StartedAtText = "since " + ctx.IdleStartedUtc.ToLocalTime().ToString("HH:mm");
    }
}
