#if UNITY_EDITOR
using System;
using UnityEditor;

// Adds "Use Updated Profiles And Monsters" to the Journal's ⋮ menu. Brings the People list up to the latest
// profiles and adds every monster from the script, known from the start. Siren, Merman and Marid are the ones the
// accusations point at. Pictures already set are kept, and the old sample monsters are taken out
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
            "Siren", "Aquatic  ·  Greek  ·  Threat level 1 on land, 5 at sea",
            "Aquatic creatures of deadly beauty. They sing ghostly songs to lure sailors off their ships and feed on their corpses. Have the upper body of a woman and the lower body of a fish. Have silver scales. Can hear them singing both day and night.",
            "Sound disruptions and freezing."
        },
        new[]
        {
            "Merman", "Aquatic  ·  Mesopotamian  ·  Threat level 3 on land, 4 at sea",
            "Aquatic creatures that live near coastal cities. They sneak into people's homes and eat them alive. They appear human during the day and only reveal their true nature at night. Have the upper head/body of a fish and the lower body of a man. Like their siren cousins, they sing but only at night. Has greenish-blue scales.",
            "Perfume, and drying out in extreme heat (fire dries out the best)."
        },
        new[]
        {
            "Marid", "Water jinn  ·  Arabic  ·  Threat level 4.5 on land and at sea",
            "Water Jinn of rebellious nature. Love to cause disturbances, especially against authority figures. Can create storms of massive destruction, sometimes on the level of typhoons or hurricanes. Shapeshifts between humanoid, scaled serpent, and ghostly creature. Has greenish-blue scales. Awful singing voice. Always leave a water trail in their wake.",
            "Strong binding magic and freezing."
        },
        new[]
        {
            "Wendigo", "Dead spirit  ·  Indigenous North American  ·  Threat level 1 by day, 5 by night",
            "Malevolent spirit of insatiable hunger. Stalks and eats humans at night, and can possess them to make them cannibals. An emaciated, skeletal figure with ashen skin, giant claws and teeth, and no wings. Can grow up to 9 feet tall. Lives in cold tundra climates (originally from Canada). Can imitate humans and be any sex or gender.",
            "Silver, steel or iron through the heart."
        },
        new[]
        {
            "Obayifo", "Living vampire  ·  West African  ·  Threat level 3 by day, 5 by night",
            "Soul-sucking vampire that hunts both day and night, feeding on human blood, fear and despair. Starts as a witch who grows so jealous she becomes an obayifo. Travels to her victims as a phosphorus ball of light. Giant teeth, bat wings and small claws. Obsessed with food and always appears hungry. Female, but can possess anyone. Can imitate humans. Lives in tropical climates (originally from Ghana).",
            "Binding circles and sunlight."
        },
        new[]
        {
            "Manananggal", "Living night creature  ·  Filipino  ·  Threat level 2 by day, 5 by night",
            "Fierce creature of the night that splits its torso from its lower body to fly. Hunts and eats humans, sucking their blood. Giant teeth, claws and bat wings. Usually female, but male versions exist. Cannot possess people. Lives in tropical or oceanic climates (originally from the Philippines).",
            "Salt, ash, garlic, or fire to the lower half of the body."
        },
        new[]
        {
            "Werewolf", "Living shapeshifter  ·  Universal  ·  Threat level 1 by day, 3.5 by night",
            "Shapeshifts between human and canine, not always a wolf. Enhanced senses, especially sight and smell. Most violent during the full moon. Aggressive and attacks on sight, but doesn't eat people. Large, with the torso and hind legs of a canine and the legs of a man. Large claws and teeth. Can live in any environment.",
            "Silver weapons."
        },
        new[]
        {
            "Mummy", "Undead  ·  Ancient Egyptian  ·  Threat level 3",
            "A powerful form of the undead, bandaged and buried in Ancient Egyptian times. Has a fully working mind and memories. Magic casters that can perform deadly spells. A shriveled, decayed skeleton wrapped in bandages, sometimes decorated with jewelry. Lives in hot, dry climates.",
            "Fire, unwrapping and water. Salt helps them."
        },
        new[]
        {
            "Ghoul", "Dead  ·  Arabic, later European  ·  Threat level 2",
            "Pesky creatures of decay. Stalk graveyards, deserts and other places of the dead to eat the flesh of the newly dead. Cannibalistic by nature. Humans who eat human flesh, or die near places of the dead, can turn into ghouls. Can live in any environment.",
            "Light."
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