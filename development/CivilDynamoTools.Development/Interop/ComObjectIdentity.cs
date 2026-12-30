using System.Globalization;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.DatabaseServices;

namespace CivilDynamoTools.Development.Interop;

/// <summary>
/// Asks an object's COM counterpart which database object it stands for. A handle cannot answer that, because
/// a drawing and a loaded copy of its file have the same handles. The ObjectID differs between them.
/// </summary>
internal static class ComObjectIdentity
{
    public static long ReadObjectId(DBObject obj)
    {
        object com = obj.AcadObject;
        try
        {
            return Convert.ToInt64((object)((dynamic)com).ObjectID, CultureInfo.InvariantCulture);
        }
        finally
        {
            // Not left to the garbage collector: it could run after the object's database is gone.
            if (Marshal.IsComObject(com))
                Marshal.ReleaseComObject(com);
        }
    }

    public static long ToComValue(ObjectId id) => id.OldIdPtr.ToInt64();
}
