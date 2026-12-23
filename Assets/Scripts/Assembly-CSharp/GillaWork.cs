using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public static class GillaWork
{
#if UNITY_WEBGL && !UNITY_EDITOR
    public const bool OneThread = true;
    public static readonly TaskScheduler Scheduler = new Inline();
#else
    public static readonly bool OneThread = false;
    public static readonly TaskScheduler Scheduler = TaskScheduler.Default;
#endif

    public static Task Run(Action work)
    {
        return Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.DenyChildAttach, Scheduler);
    }

    public static Task<T> Run<T>(Func<T> work)
    {
        return Run(work, CancellationToken.None);
    }

    public static Task<T> Run<T>(Func<T> work, CancellationToken drop)
    {
        return Task.Factory.StartNew(work, drop, TaskCreationOptions.DenyChildAttach, Scheduler);
    }

    public static void Queue(Action<object> work)
    {
        Run(() => work(null));
    }

    public static Task Delay(int ms)
    {
        return Delay(ms, CancellationToken.None);
    }

    public static async Task Delay(int ms, CancellationToken stop)
    {
        if (!OneThread)
        {
            await Task.Delay(ms, stop);
            return;
        }
        float until = Time.realtimeSinceStartup + ms / 1000f;
        while (Time.realtimeSinceStartup < until)
        {
            await Awaitable.NextFrameAsync(stop);
        }
    }

    private sealed class Inline : TaskScheduler
    {
        public override int MaximumConcurrencyLevel { get { return 1; } }

        protected override void QueueTask(Task task)
        {
            TryExecuteTask(task);
        }

        protected override bool TryExecuteTaskInline(Task task, bool queued)
        {
            return !queued && TryExecuteTask(task);
        }

        protected override IEnumerable<Task> GetScheduledTasks()
        {
            return Array.Empty<Task>();
        }
    }
}
