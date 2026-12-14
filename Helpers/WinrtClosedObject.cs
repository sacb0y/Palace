using System.Runtime.InteropServices;

namespace Palace.Helpers;

/// <summary>
/// WinRT / WinUI closed-object failures (window or XAML object already torn down).
/// WinUI-free so Palace.Tests can match without WinRT.
/// </summary>
public static class WinrtClosedObject
{
    /// <summary>
    /// HRESULT 0x800710DD — Win32 <c>ERROR_INVALID_OPERATION</c> (4317). WinUI surfaces this as
    /// "The object has been closed" / "The window is already closed" when creating or touching
    /// XAML brushes after the host window or page is gone.
    /// </summary>
    public const int HResult = unchecked((int)0x800710DD);

    public static bool Matches(Exception? exception)
    {
        for (var ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is COMException com && com.HResult == HResult)
            {
                return true;
            }

            if (string.Equals(ex.GetType().Name, "ObjectClosedException", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
