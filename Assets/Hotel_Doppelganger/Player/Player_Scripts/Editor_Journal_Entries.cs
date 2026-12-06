#if UNITY_EDITOR
using System;
using UnityEditor;

// Adds "Use Updated Profiles And Monsters" to the Journal's ⋮ menu. Brings the People list up to the latest
// profiles and adds the Siren, Merman and Marid entries the accusations point at, known from the start. Pictures
// already set are kept, and the old sample monsters are taken out
public static class JournalEntriesMenu
{
    private static readonly string[][] People =
    {
        new[] { "James", "Tech billionaire  ·  Age 31", "In town for an important business meeting. Cold and dismissive." },
        new[] { "Helena", "Socialite  ·  Age 29", "James's girlfriend. Here with James on a business trip. Dramatic and tearful." },
        new[] { "Carmela", "Travelling physician  ·  Age 40", "Called to the hotel to deliver medicine to a guest. Stand-offish and paranoid." },
        new[] { "Murray", "Businessman  ·  Age 53", "Runs a successful coastal restaurant chain. Friendly and agreeable." },
        new[] { "Zain", "Drunkard  ·  Age 30", "Only here for the bar, not a hotel room. Has been drinking all night." },
        new[] { "Yaroslava", "Hotel guest?  ·  Age 61", "We're not sure why she's at the hotel. Shifty and suspicious." }
    };

    // Name, type, description, weakness. The wording is what the deductions click on
    private static readonly string[][] Monsters =
    {
        new[]
        {
            "Siren", "Aquatic  ·  Threat level 1 on land, 5 at sea",
            "Aquatic creatures of deadly beauty. They sing ghostly songs to lure sailors off their ships and feed on their corpses. Have the upper body of a woman and the lower body of a fish. Have silver scales. Can hear them singing both day and night.",
            "Sound disruptions and freezing."
        },
        new[]
        {
            "Merman", "Aquatic  ·  Threat level 3 on land, 4 at sea",
            "Aquatic creatures that live near coastal cities. They sneak into people's homes and eat them alive. They appear human during the day and only reveal their true nature at night. Have the upper head/body of a fish and the lower body of a man. Like their siren cousins, they sing but only at night. Has greenish-blue scales.",
            "Perfume, and drying out in extreme heat (fire dries out the best)."
        },
        new[]
        {
            "Marid", "Water jinn  ·  Threat level 4.5 on land and at sea",
            "Water Jinn of rebellious nature. Love to cause disturbances, especially against authority figures. Can create storms of massive destruction, sometimes on the level of typhoons or hurricanes. Shapeshifts between humanoid, scaled serpent, and ghostly creature. Has greenish-blue scales. Awful singing voice. Always leave a water trail in their wake.",
            "Strong binding magic and freezing."
        }
    };

    [UnityEditor.MenuItem("CONTEXT/Journal/Use Updated Profiles And Monsters")]
    private static void UseUpdatedEntries(MenuCommand command)
    {
        var journal = new SerializedObject(command.context);
        SerializedProperty people = journal.FindProperty("people");
        SerializedProperty creatures = journal.FindProperty("creatures");
        if (people == null || creatures == null) return;

        foreach (string[] person in People)
        {
            SerializedProperty entry = FindOrAdd(people, person[0]);
            entry.FindPropertyRelative("role").stringValue = person[1];
            entry.FindPropertyRelative("description").stringValue = person[2];
        }

        for (int i = creatures.arraySize - 1; i >= 0; i--)
        {
            string description = creatures.GetArrayElementAtIndex(i).FindPropertyRelative("description").stringValue ?? string.Empty;
            if (description.StartsWith("Sample text", StringComparison.Ordinal)) creatures.DeleteArrayElementAtIndex(i);
        }

        foreach (string[] monster in Monsters)
        {
            SerializedProperty entry = FindOrAdd(creatures, monster[0]);
            entry.FindPropertyRelative("kind").stringValue = monster[1];
            entry.FindPropertyRelative("description").stringValue = monster[2];
            entry.FindPropertyRelative("weakness").stringValue = monster[3];
            entry.FindPropertyRelative("startsKnown").boolValue = true;
        }

        journal.ApplyModifiedProperties();
    }

    // Matched by name, capitals ignored. A new entry starts blank apart from its name
    private static SerializedProperty FindOrAdd(SerializedProperty list, string name)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty entry = list.GetArrayElementAtIndex(i);
            if (string.Equals(entry.FindPropertyRelative("name").stringValue?.Trim(), name, StringComparison.OrdinalIgnoreCase)) return entry;
        }

        list.InsertArrayElementAtIndex(list.arraySize);
        SerializedProperty added = list.GetArrayElementAtIndex(list.arraySize - 1);
        added.FindPropertyRelative("name").stringValue = name;
        SerializedProperty picture = added.FindPropertyRelative("picture");
        if (picture != null) picture.objectReferenceValue = null;
        return added;
    }
}
#endif
