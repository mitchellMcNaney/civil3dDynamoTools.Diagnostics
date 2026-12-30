using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace CivilDynamoTools.Development.Probe;

/// <summary>
/// Watches a drawing for changes while the probe runs. A detection aid, not a guarantee: it sees only
/// what AutoCAD announces, and it records which step was active, not what caused the change (Civil 3D,
/// Dynamo or another add-in may be responsible).
/// </summary>
internal sealed class ChangeAudit : IDisposable
{
    private readonly Database _db;
    private readonly Handle _startSeed;
    private readonly Dictionary<(ProbeStep During, AuditEvent Event), int> _observed = new();
    private readonly HashSet<RuntimeTypeName> _objectTypes = new();
    private bool _disposed;

    public ChangeAudit(Database db)
    {
        _db = db;
        _startSeed = db.Handseed;
        DbmodBefore = ReadDbmod();
        try
        {
            _db.ObjectAppended += OnAppended;
            _db.ObjectUnappended += OnUnappended;
            _db.ObjectModified += OnModified;
            _db.ObjectErased += OnErased;
            _db.ObjectOpenedForModify += OnOpenedForModify;
            _db.SystemVariableChanged += OnSystemVariableChanged;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The step running now; observed changes are filed under it.</summary>
    public ProbeStep Current { get; set; } = ProbeStep.Starting;

    public IReadOnlyDictionary<(ProbeStep During, AuditEvent Event), int> Observed => _observed;

    public IReadOnlyCollection<RuntimeTypeName> ObjectTypes => _objectTypes;

    public int DbmodBefore { get; }

    public int DbmodNow => ReadDbmod();

    /// <summary>The next handle to be assigned moved, so something was given a place in the drawing.</summary>
    public bool HandleSeedChanged => _db.Handseed != _startSeed;

    public long HandlesAssigned => _db.Handseed.Value - _startSeed.Value;

    public bool HasObservedChange => _observed.Count > 0 || HandleSeedChanged;

    /// <summary>True if this handle had not been given out yet when the audit started.</summary>
    public bool IsAssignedSinceStart(Handle handle) => handle.Value >= _startSeed.Value;

    public AuditSnapshot Snapshot() => new(
        new Dictionary<(ProbeStep, AuditEvent), int>(_observed), _objectTypes.ToList(), HandleSeedChanged, DbmodBefore, DbmodNow);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        _db.ObjectAppended -= OnAppended;
        _db.ObjectUnappended -= OnUnappended;
        _db.ObjectModified -= OnModified;
        _db.ObjectErased -= OnErased;
        _db.ObjectOpenedForModify -= OnOpenedForModify;
        _db.SystemVariableChanged -= OnSystemVariableChanged;
    }

    private void OnAppended(object sender, ObjectEventArgs e) => Record(AuditEvent.ObjectAdded, () => e.DBObject);

    /// <summary>An addition was undone, for example by discarding the transaction.</summary>
    private void OnUnappended(object sender, ObjectEventArgs e) => Record(AuditEvent.ObjectAdditionUndone, () => e.DBObject);

    private void OnModified(object sender, ObjectEventArgs e) => Record(AuditEvent.ObjectModified, () => e.DBObject);

    private void OnErased(object sender, ObjectErasedEventArgs e) => Record(AuditEvent.ObjectErased, () => e.DBObject);

    private void OnOpenedForModify(object sender, ObjectEventArgs e) => Record(AuditEvent.ObjectOpenedForModify, () => e.DBObject);

    private void OnSystemVariableChanged(object sender, Autodesk.AutoCAD.DatabaseServices.SystemVariableChangedEventArgs e)
        => Count(AuditEvent.SystemVariableChanged);

    private void Record(AuditEvent kind, Func<DBObject> changed)
    {
        Count(kind);
        try
        {
            _objectTypes.Add(RuntimeTypeName.From(changed().GetType()));
        }
        catch
        {
            // An exception must not escape into AutoCAD's event code; the change is already counted.
        }
    }

    private void Count(AuditEvent kind)
        => _observed[(Current, kind)] = _observed.GetValueOrDefault((Current, kind)) + 1;

    private static int ReadDbmod() => Convert.ToInt32(Application.GetSystemVariable("DBMOD"));
}
