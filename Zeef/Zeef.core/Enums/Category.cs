namespace Zeef.core.Enums;

/// <summary>What a software download is, and so which library folder it lands in.</summary>
public enum Category
{
    /// <summary>Not chosen.</summary>
    None = 0,

    /// <summary>Programs: <c>Software/&lt;release&gt;/</c>.</summary>
    Software = 1,

    /// <summary>Games: <c>Games/&lt;release&gt;/</c>.</summary>
    Games = 2,
}
