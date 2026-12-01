using UnityEngine;

public sealed class ApartmentToilet : MonoBehaviour
{
    private const string AchievementKey = "Terry.Achievements.FalconToilet.v1";
    private const float UseDistance = .94f;
    private static readonly Color Ink = new Color32(17, 26, 30, 244);
    private static readonly Color Paper = new Color32(239, 239, 225, 255);
    private static readonly Color Accent = new Color32(155, 214, 188, 255);

    [SerializeField] private Transform usePoint;
    private float dialogueUntil, achievementUntil;
    private GUIStyle dialogue, caption, heading, button;

    public bool TryInteract(Transform player)
    {
        if (!WithinReach(player)) return false;
        dialogueUntil = Time.unscaledTime + 3.4f;
        if (!PlayerPrefs.HasKey(AchievementKey))
        {
            PlayerPrefs.SetInt(AchievementKey, 1);
            PlayerPrefs.Save();
            achievementUntil = Time.unscaledTime + 4.7f;
        }
        return true;
    }

    private bool WithinReach(Transform player)
    {
        return (player.position - usePoint.position).sqrMagnitude <= UseDistance * UseDistance;
    }

    public void DrawPrompt(Transform player, float width, float height)
    {
        if (!WithinReach(player)) return;
        button ??= new GUIStyle(GUI.skin.button) { fontSize = 17 };
        if (GUI.Button(new Rect(width / 2 - 142, height - 70, 284, 42), "Осмотреть туалет [E]", button))
            TryInteract(player);
    }

    public void DrawFeedback(float width, float height)
    {
        if (Time.unscaledTime < dialogueUntil)
        {
            dialogue ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 20, alignment = TextAnchor.MiddleCenter, normal = { textColor = Paper }
            };
            Rect line = new(width / 2 - 185, height - 122, 370, 38);
            Fill(line, Ink);
            GUI.Label(line, "похоже на сокола савелия", dialogue);
        }
        if (Time.unscaledTime >= achievementUntil) return;
        caption ??= new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Accent } };
        heading ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 23, fontStyle = FontStyle.Bold, normal = { textColor = Paper }
        };
        Rect panel = new(width - 301, 22, 279, 76);
        Fill(panel, Ink);
        Fill(new Rect(panel.x, panel.y, 4, panel.height), Accent);
        GUI.Label(new Rect(panel.x + 14, panel.y + 8, 248, 24), "Достижение получено", caption);
        GUI.Label(new Rect(panel.x + 14, panel.y + 33, 248, 34), "Сокол Савелий", heading);
    }

    private static void Fill(Rect area, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
