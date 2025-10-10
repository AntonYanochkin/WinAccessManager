using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinAccessManager.Core.Models
{
    /// <summary>
    /// Хранит действие которое можнно сделать с наслдеованием прав.
    /// KeepUnchanged - ничего не менять;
    /// EnableInheritance - включить наследование;
    /// RemoveInherited - удалить унаследованные правила;
    /// PreserveAsExplicit - превратить унаследованные в явные;
    /// OverrideAllowWithDeny - скрыть унаследованные права на этом уровне с помощью ACE с deny;
    /// </summary>
    public enum InheritanceAction
    {
        KeepUnchanged,           // ничего не менять
        EnableInheritance,       // включить наследование
        RemoveInherited,         // удалить унаследованные правила
        PreserveAsExplicit,      // превратить унаследованные в явные
        OverrideAllowWithDeny    // скрыть унаследованные права на этом уровне с помощью ACE с deny
    }
}
