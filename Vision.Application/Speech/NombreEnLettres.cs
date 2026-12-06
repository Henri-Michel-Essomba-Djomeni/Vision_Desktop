namespace Vision.Application.Speech;

// Convertisseur nombre entier en lettres francaises, de 0 a 100.
// Les mots sont separes par des espaces (aucun tiret, plus simple a prononcer).
public static class NombreEnLettres
{
    private static readonly string[] Units =
    [
        "zéro", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf",
        "dix", "onze", "douze", "treize", "quatorze", "quinze", "seize",
        "dix sept", "dix huit", "dix neuf"
    ];

    private static readonly string[] Tens =
    [
        "", "", "vingt", "trente", "quarante", "cinquante", "soixante", "soixante", "quatre vingt", "quatre vingt"
    ];

    public static string ToWords(int value)
    {
        if (value < 0 || value > 100)
            throw new ArgumentOutOfRangeException(nameof(value), "Nombre hors de la plage 0 a 100.");

        if (value == 100) return "cent";
        if (value == 80) return "quatre vingts";
        if (value < 20) return Units[value];

        var ten = value / 10;
        var unit = value % 10;
        if (ten == 7)
        {
            // 70 : soixante dix ; 71 : soixante et onze ; 77 : soixante dix sept
            if (unit == 0) return "soixante dix";
            if (unit == 1) return "soixante et onze";
            return "soixante " + Units[10 + unit];
        }
        if (ten == 9)
            return "quatre vingt " + Units[10 + unit];

        var tenWord = Tens[ten];
        if (unit == 0) return tenWord;
        // 21, 31, 41, 51, 61 prennent « et » ; 81 fait exception (quatre vingt un)
        if (unit == 1 && ten != 8) return tenWord + " et un";
        return tenWord + " " + Units[unit];
    }
}
