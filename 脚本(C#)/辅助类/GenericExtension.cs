using System;
using System.Collections.Generic;
using System.Text;

namespace Pack;

internal static class GenericExtension
{
    public static bool Equal<T1, T2>()
    {
        var t1 = typeof(T1);
        var t2 = typeof(T2);
        return t1 == t2 || t1.IsSubclassOf(t2) || t2.IsSubclassOf(t1);
    }
}
