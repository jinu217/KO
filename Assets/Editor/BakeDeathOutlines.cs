using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.IO;
public static class BakeDeathOutlines
{
    static float Cross(Vector2 a,Vector2 b,Vector2 c)=>(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
    static List<Vector2> Half(IEnumerable<Vector2> pts)
    {
        var h=new List<Vector2>();foreach(var v in pts){while(h.Count>=2 && Cross(h[h.Count-2],h[h.Count-1],v)<=0)h.RemoveAt(h.Count-1);h.Add(v);}h.RemoveAt(h.Count-1);return h;
    }
    [MenuItem("Tools/Player/Death/Bake Equipment Outlines")]
    public static void Bake()
    {
        const string path="Assets/Animations/1/Player/Resources/DeathOutlines.asset";
        var db=AssetDatabase.LoadAssetAtPath<DeathOutlines>(path);
        if(db==null){db=ScriptableObject.CreateInstance<DeathOutlines>();AssetDatabase.CreateAsset(db,path);}
        var list=new List<DeathOutlines.Entry>();
        var sprites=new HashSet<Sprite>();
        foreach(var id in AssetDatabase.FindAssets("t:ItemData",new[]{"Assets/Data/Item_List"})){
            var item=AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(id));
            foreach(var s in new[]{item.previewSprite,item.bodySprite,item.shoulderLeftSprite,item.shoulderRightSprite,item.handLeftSprite,item.handRightSprite,item.footLeftSprite,item.footRightSprite})if(s!=null)sprites.Add(s);
        }
        foreach(var s in sprites){
            string source=AssetDatabase.GetAssetPath(s);if(!source.EndsWith(".png",System.StringComparison.OrdinalIgnoreCase))continue;
            var tex=new Texture2D(2,2);if(!tex.LoadImage(File.ReadAllBytes(source)))continue;
            var pixels=tex.GetPixels32();var r=s.rect;float sx=(float)tex.width/s.texture.width,sy=(float)tex.height/s.texture.height;
            var points=new HashSet<Vector2>();
            for(int y=(int)(r.yMin*sy);y<Mathf.RoundToInt(r.yMax*sy);y++){
                int l=int.MaxValue,h=-1;
                for(int x=(int)(r.xMin*sx);x<Mathf.RoundToInt(r.xMax*sx);x++)if(pixels[y*tex.width+x].a>=64){l=Mathf.Min(l,x);h=x;}
                if(h<0)continue;
                foreach(int x in new[]{l,h+1})foreach(int cy in new[]{y,y+1})
                    points.Add((new Vector2(x/sx-r.x,cy/sy-r.y)-s.pivot)/s.pixelsPerUnit);
            }
            Object.DestroyImmediate(tex);
            if(points.Count<3)continue;
            var sorted=points.OrderBy(v=>v.x).ThenBy(v=>v.y).ToList();
            list.Add(new DeathOutlines.Entry{sprite=s,points=Half(sorted).Concat(Half(sorted.AsEnumerable().Reverse())).ToArray()});
        }
        db.entries=list.ToArray();EditorUtility.SetDirty(db);AssetDatabase.SaveAssets();Debug.Log("OUTLINES "+list.Count);
    }
}
