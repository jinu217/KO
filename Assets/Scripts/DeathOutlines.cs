using UnityEngine;
public class DeathOutlines : ScriptableObject
{
    [System.Serializable] public class Entry { public Sprite sprite; public Vector2[] points; }
    public Entry[] entries;
    public Vector2[] Get(Sprite s)
    {
        foreach(var e in entries) if(e.sprite==s)return e.points;
        return s.vertices;
    }
}
