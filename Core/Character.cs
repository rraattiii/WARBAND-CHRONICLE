record NativeSkill(int Index, string Id, string Name, string Attribute, int Level);

record CharacterStats(int Strength, int Agility, int Intelligence, int Charisma,
                      int AttributePoints, int SkillPoints, int ProficiencyPoints,
                      long? Renown, long? Honour, long? RightToRule,
                      NativeSkill[]? Skills, float[] Proficiencies);

record ExperienceProgress(int? Start, int Target, int Remaining, double? Fraction)
{
    // Cumulative hero thresholds from Module Troops and the Warband experience table.
    // The references disagree at level 33. Do not extrapolate into overflow levels.
    static readonly int?[] Boundaries = [
        0, 600, 1360, 2296, 3426, 4768, 6345, 8179, 10297, 13010,
        16161, 19806, 24007, 28832, 34362, 40682, 47892, 56103, 65441, 77233,
        90809, 106425, 124371, 144981, 168636, 195769, 226879, 262533, 303381, 350164,
        412091, 484440, null, 667638, 782877, 917424, 1074494, 1257843, 1471851, 1721626,
        2070551, 2489361, 2992033, 3595340, 4319408, 5188389, 6231267, 7482821, 8984785, 11236531,
        14051314, 17569892, 21968215, 27466219, 34338823, 42929679, 53668349, 67091786,
        83871183, 160204600, 320304600, 644046000
    ];

    public static ExperienceProgress? At(int level, int xp)
    {
        if (level < 1 || level >= Boundaries.Length || Boundaries[level] is not int next ||
            xp < 0 || xp >= next) return null;
        int? start = Boundaries[level - 1];
        if (xp < start) return null;
        return new(start, next, next - xp, (xp - start) / (double?)(next - start));
    }
}
