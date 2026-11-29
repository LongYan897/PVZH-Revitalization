using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Pack;

public static class IntExtension
{
    public static bool In(this int value,int min,int max)
    {
        return value >= min && value <= max;
    }
}
