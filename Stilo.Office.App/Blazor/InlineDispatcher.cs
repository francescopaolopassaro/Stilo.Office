using Microsoft.AspNetCore.Components;

namespace Stilo.Office.Blazor;

/// <summary>
/// Dispatcher Blazor "inline": tutti gli eventi del WebView di Avalonia arrivano già sul
/// thread UI di Avalonia, quindi l'invocazione viene eseguita direttamente sul chiamante
/// (l'unico marshaling necessario è quello fatto da Avalonia stesso con Dispatcher.UIThread).
/// </summary>
public sealed class InlineDispatcher : Dispatcher
{
    public static readonly InlineDispatcher Instance = new();

    public override bool CheckAccess() => true;

    public override Task InvokeAsync(Action workItem)
    {
        workItem();
        return Task.CompletedTask;
    }

    public override Task InvokeAsync(Func<Task> workItem) => workItem();

    public override Task<TResult> InvokeAsync<TResult>(Func<TResult> workItem) =>
        Task.FromResult(workItem());

    public override Task<TResult> InvokeAsync<TResult>(Func<Task<TResult>> workItem) => workItem();
}
