namespace Kluskat.core.Enums;

/// <summary>The colour of an animal's coat. Which ones an animal can have is in <see cref="Models.Vachten"/>.</summary>
public enum Vacht
{
    /// <summary>Not chosen: the animal's own default coat.</summary>
    None = 0,

    /// <summary>The ginger cat, Kluskat's own.</summary>
    Rood = 1,

    /// <summary>Grey: a grey tabby, or the grey Dutch rabbit.</summary>
    Grijs = 2,

    /// <summary>Black, with amber eyes.</summary>
    Zwart = 3,

    /// <summary>White; the white rabbit has pink eyes.</summary>
    Wit = 4,

    /// <summary>The tortoiseshell cat: dark with ginger patches.</summary>
    Lapjes = 5,

    /// <summary>The chocolate ("havanna") rabbit.</summary>
    Bruin = 6,

    /// <summary>The agouti rabbit, the colour of a wild one.</summary>
    Wildkleur = 7,
}
