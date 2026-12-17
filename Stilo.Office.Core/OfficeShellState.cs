using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Stilo.Office.Core;

/// <summary>
/// Ponte verso il dispatcher UI di Avalonia: le notifiche di stato devono arrivare sul thread UI
/// (dove vivono i binding e la chrome nativa) anche quando lo stato è modificato dal lato Blazor,
/// che gira su un altro thread logico dello stesso processo.
/// </summary>
public static class UiThread
{
    /// <summary>Impostato dall'app all'avvio: Dispatcher.UIThread.Post.</summary>
    public static Action<Action>? Marshaller { get; set; }

    /// <summary>Esegue l'azione sul thread UI (o in linea se il marshaller non è ancora impostato).</summary>
    public static void Post(Action action)
    {
        var marshaller = Marshaller;
        if (marshaller is null) action();
        else marshaller(action);
    }
}

/// <summary>
/// Una sessione aperta: un documento/istanza di modulo con la sua tab.
/// Il contenuto vive in <see cref="Document"/> (oggetto del modulo: html, foglio, deck, byte pdf),
/// così cambiare tab non perde lo stato.
/// </summary>
public sealed class OfficeSession : INotifyPropertyChanged
{
    private string _title;
    private string? _path;
    private bool _isSelected;
    private bool _isDirty;
    private object? _document;

    public OfficeSession(OfficeModule module, string? path = null, string? title = null)
    {
        Module = module;
        _path = path;
        _title = title ?? (module == OfficeModule.Calendar ? Loc.T("mod.calendar") : path is null ? Loc.T("doc.untitled") : System.IO.Path.GetFileName(path));
    }

    public Guid Id { get; } = Guid.NewGuid();

    public OfficeModule Module { get; }

    /// <summary>Percorso del file aperto (null se il documento è nuovo).</summary>
    public string? Path
    {
        get => _path;
        set
        {
            if (_path == value) return;
            _path = value;
            Raise(nameof(Path));
        }
    }

    /// <summary>Etichetta mostrata nella tab.</summary>
    public string Title
    {
        get => _title;
        set
        {
            if (_title == value) return;
            _title = value;
            Raise(nameof(Title));
        }
    }

    /// <summary>True sulla tab attiva (stile della tab in Avalonia).</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            Raise(nameof(IsSelected));
        }
    }

    /// <summary>True se il documento ha modifiche non salvate (punto nella tab).</summary>
    public bool IsDirty
    {
        get => _isDirty;
        set
        {
            if (_isDirty == value) return;
            _isDirty = value;
            Raise(nameof(IsDirty));
        }
    }

    /// <summary>Stato vivo del modulo (WriterDoc / CalcDoc / DeckDoc / PdfDoc), creato dalla pagina Blazor.</summary>
    public object? Document
    {
        get => _document;
        set
        {
            if (ReferenceEquals(_document, value)) return;
            _document = value;
            Raise(nameof(Document));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    // Le notifiche passano per UiThread: il lato Blazor può aggiornare titolo/percorso/dirty
    // senza dover conoscere il dispatcher di Avalonia.
    private void Raise(string name) => UiThread.Post(() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name)));
}

/// <summary>
/// Stato condiviso della shell: elenco sessioni (tab) e sessione attiva.
/// Vive nel processo unico: sia la chrome nativa Avalonia sia le pagine Blazor si agganciano
/// agli eventi qui (nessun messaggio IPC per il cambio tab/modulo).
/// </summary>
public sealed class OfficeShellState : INotifyPropertyChanged
{
    private OfficeSession? _active;

    public static OfficeShellState Instance { get; } = new();

    private readonly TaskCompletionSource _uiReady = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completato quando il layout Blazor ha eseguito il primo render (WebView + bridge JS pronti).</summary>
    public Task UiReady => _uiReady.Task;

    public void SignalUiReady() => _uiReady.TrySetResult();

    /// <summary>Un componente nella WebView entra/esce dal pieno schermo (true = entra): la finestra nativa lo segue.</summary>
    public event Action<bool>? FullscreenRequested;

    public void SetFullscreen(bool on) => UiThread.Post(() => FullscreenRequested?.Invoke(on));

    private OfficeShellState()
    {
        Sessions.CollectionChanged += (_, _) => Raise(nameof(HasSessions));
    }

    public ObservableCollection<OfficeSession> Sessions { get; } = new();

    /// <summary>Sessione visualizzata; null = vista Home (la chrome nativa mostra la home).</summary>
    public OfficeSession? ActiveSession
    {
        get => _active;
        private set
        {
            if (ReferenceEquals(_active, value)) return;
            if (_active is not null) _active.IsSelected = false;
            _active = value;
            if (_active is not null) _active.IsSelected = true;
            Raise(nameof(ActiveSession));
            Raise(nameof(HasActiveSession));
            Raise(nameof(ActiveIsNative));
            Raise(nameof(ActiveIsWeb));
        }
    }

    public bool HasSessions => Sessions.Count > 0;

    public bool HasActiveSession => ActiveSession is not null;

    /// <summary>True se la sessione attiva è un modulo nativo Avalonia (non ospitato nella WebView Blazor).</summary>
    public bool ActiveIsNative => ActiveSession?.Module is OfficeModule.Images or OfficeModule.Calendar or OfficeModule.Project;
    public bool ActiveIsWeb => ActiveSession is not null && !ActiveIsNative;

    /// <summary>Ogni cambiamento (sessioni, attiva, titoli): la chrome e la UI Blazor si ri-agganciano.</summary>
    public event Action? Changed;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Crea una sessione nuova e la rende attiva.</summary>
    public OfficeSession NewSession(OfficeModule module, string? path = null, string? title = null, object? document = null)
    {
        var session = new OfficeSession(module, path, title);
        if (document is not null) session.Document = document;   // contenuto iniziale (modelli)
        Sessions.Add(session);
        ActiveSession = session;
        Changed?.Invoke();
        return session;
    }

    public void Activate(OfficeSession? session)
    {
        if (session is null) return;
        ActiveSession = session;
        Changed?.Invoke();
    }

    /// <summary>Torna alla vista Home (le sessioni restano aperte nelle tab).</summary>
    public void ShowHome()
    {
        ActiveSession = null;
        Changed?.Invoke();
    }

    public void Close(OfficeSession session)
    {
        var index = Sessions.IndexOf(session);
        if (index < 0) return;

        Sessions.Remove(session);
        if (ReferenceEquals(ActiveSession, session))
        {
            ActiveSession = Sessions.Count == 0
                ? null
                : Sessions[Math.Min(index, Sessions.Count - 1)];
        }
        Changed?.Invoke();
    }

    /// <summary>Chiude tutte le sessioni (usato dal test di fumo e dallo spegnimento).</summary>
    public void CloseAll()
    {
        while (Sessions.Count > 0) Close(Sessions[0]);
    }

    /// <summary>Click sulla rail: attiva l'ultima sessione del modulo, altrimenti ne crea una nuova.</summary>
    public void ActivateOrCreate(OfficeModule module)
    {
        for (var i = Sessions.Count - 1; i >= 0; i--)
        {
            if (Sessions[i].Module != module) continue;
            Activate(Sessions[i]);
            return;
        }
        NewSession(module);
    }

    /// <summary>Sessione già aperta su quel percorso (aprire due volte lo stesso file non duplica le tab).</summary>
    public OfficeSession? FindByPath(string path) =>
        Sessions.FirstOrDefault(s => string.Equals(s.Path, path, StringComparison.OrdinalIgnoreCase));

    /// <summary>Segnala un cambiamento esterno (es. titolo del documento aggiornato).</summary>
    public void NotifyChanged() => Changed?.Invoke();

    private void Raise(string name) =>
        UiThread.Post(() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name)));
}
