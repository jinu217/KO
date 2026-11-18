using System.Collections;
using UnityEngine;

// Generates no physics-root motion. The visual Body alone falls onto the floor.
public static class PlayerDeathMotion
{
    public static IEnumerator Play(GameObject player, Animator animator, Rigidbody2D rb, LayerMask groundLayers)
    {
        if (animator == null) animator = player.GetComponentInChildren<Animator>(true);
        if (animator != null) animator.enabled = false;
        var collider = player.GetComponent<Collider2D>();
        float floor = collider != null ? collider.bounds.min.y : player.transform.position.y;
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0, Mathf.Min(0, rb.linearVelocity.y));
            float wait = 0;
            while (rb.simulated && collider != null && wait < 2f)
            {
                var origin = new Vector2(collider.bounds.center.x, collider.bounds.min.y + .06f);
                if (Physics2D.Raycast(origin, Vector2.down, .16f, groundLayers).collider != null) break;
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            rb.linearVelocity = Vector2.zero;
            if (collider != null)
            {
                var hit = Physics2D.Raycast(collider.bounds.center, Vector2.down, 150f, groundLayers);
                floor = hit.collider != null ? hit.point.y : collider.bounds.min.y;
            }
            rb.simulated = false;
        }
        if (animator == null) yield break;
        var clip = Resources.Load<AnimationClip>("PlayerDeath");
        if (clip == null) { Debug.LogWarning("Tools/Player/Death/Generate And Setup를 먼저 실행하세요."); yield break; }
        Transform body = animator.transform.Find("Body");
        if (body == null) yield break;
        var nodes = body.GetComponentsInChildren<Transform>(true);
        var positions = new Vector3[nodes.Length];
        var rotations = new Quaternion[nodes.Length];
        var scales = new Vector3[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        { positions[i] = nodes[i].localPosition; rotations[i] = nodes[i].localRotation; scales[i] = nodes[i].localScale; }
        animator.enabled = false;
        var appearance=player.GetComponent<PlayerAppearance>();
        if (appearance!=null) appearance.enabled=false;
        var pose = new RestingPose(body);
        float elapsed = 0;
        while (elapsed < clip.length)
        {
            clip.SampleAnimation(animator.gameObject, elapsed);
            float blend = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / .12f));
            if (blend < 1)
                for (int i = 0; i < nodes.Length; i++)
                {
                    nodes[i].localPosition = Vector3.Lerp(positions[i], nodes[i].localPosition, blend);
                    nodes[i].localRotation = Quaternion.Slerp(rotations[i], nodes[i].localRotation, blend);
                    nodes[i].localScale = Vector3.Lerp(scales[i], nodes[i].localScale, blend);
                }
            pose.Apply(floor, elapsed, blend);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        clip.SampleAnimation(animator.gameObject, clip.length);
        pose.Apply(floor, clip.length, 1f);
        yield return new WaitForSecondsRealtime(.25f);
    }
    sealed class RestingPose
    {
        readonly Transform body;
        readonly SpriteRenderer torso, head, frontBoot, backBoot, frontArm, backArm, frontHand, backHand, sword;
        readonly SpriteRenderer[] renderers;
        public RestingPose(Transform root)
        {
            body=root;
            renderers=root.GetComponentsInChildren<SpriteRenderer>(true);
            torso=Find("Body"); head=Find("Head");
            frontBoot=Find("Foot_F"); backBoot=Find("Foot_B");
            frontArm=Find("Shoulder_F"); backArm=Find("Shoulder_B");
            frontHand=Find("Hand_F"); backHand=Find("Hand_B"); sword=Find("Sword");
        }
        SpriteRenderer Find(string name) => System.Array.Find(renderers,r=>r.name==name && r.sprite!=null);
        readonly DeathOutlines outlines=Resources.Load<DeathOutlines>("DeathOutlines");
        Bounds Shape(SpriteRenderer part)
        {
            var vertices=outlines != null ? outlines.Get(part.sprite) : part.sprite.vertices;
            var bounds=new Bounds();
            for(int i=0;i<vertices.Length;i++)
            {
                Vector2 v=vertices[i];
                var point=part.transform.TransformPoint(new Vector3(part.flipX?-v.x:v.x,part.flipY?-v.y:v.y,0));
                if(i==0) bounds=new Bounds(point,Vector3.zero); else bounds.Encapsulate(point);
            }
            return bounds;
        }
        void Place(SpriteRenderer part,float x,float bottom,float weight)
        {
            if(part==null || part.sprite==null)return;
            var b=Shape(part);
            part.transform.position+=new Vector3(x-b.center.x,bottom-b.min.y,0)*weight;
        }
        public void Apply(float floor,float time,float blend)
        {

            float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.88f,time));
            float low=float.PositiveInfinity;
            foreach(var r in renderers)
                if(r!=sword && r.enabled && r.sprite!=null)low=Mathf.Min(low,Shape(r).min.y);
            if (float.IsPositiveInfinity(low)) return;
            if (torso == null || head == null)
            {
                body.position += Vector3.up * (floor - low) * blend;
                return;
            }
            var core=Shape(torso);
            body.position+=Vector3.up*(floor-Mathf.Lerp(low,core.min.y,settle))*blend;
            if(settle<=0)return;
            core=Shape(torso);
            float dir=Mathf.Sign(Shape(head).center.x-core.center.x);
            float width=core.size.x;
            Place(head,core.center.x+dir*(width*.42f+Shape(head).extents.x*.80f),floor+.02f*width,settle);
            if (backBoot != null) Place(backBoot,core.center.x-dir*(width*.37f+Shape(backBoot).extents.x*.86f),floor+.06f*width,settle);
            if (frontBoot != null) Place(frontBoot,core.center.x-dir*(width*.38f+Shape(frontBoot).extents.x*.59f),floor,settle);
            Place(backArm,core.center.x+dir*width*.28f,floor+width*.18f,settle);
            Place(frontArm,core.center.x+dir*width*.22f,floor+width*.07f,settle);
            Place(backHand,core.center.x+dir*width*.65f,floor+.03f*width,settle);
            Place(frontHand,core.center.x-dir*width*.16f,floor,settle);
            if(sword==null)return;
            // Measure the blade in world space so flipped rigs use the same floor.
            var vs=outlines != null ? outlines.Get(sword.sprite) : sword.sprite.vertices;
            Vector2 mean=Vector2.zero;
            foreach(var v in vs)mean+=(Vector2)sword.transform.TransformPoint(v);
            mean/=vs.Length;
            float xx=0, yy=0, xy=0;
            foreach(var v in vs){Vector2 d=(Vector2)sword.transform.TransformPoint(v)-mean;xx+=d.x*d.x;yy+=d.y*d.y;xy+=d.x*d.y;}
            float angle=.5f*Mathf.Atan2(2*xy,xx-yy)*Mathf.Rad2Deg;
            var parent=sword.transform.parent;
            var currentAxis=parent.InverseTransformVector(Quaternion.Euler(0,0,angle)*Vector3.right);
            var groundAxis=parent.InverseTransformVector(Vector3.right);
            float localTurn=Vector2.SignedAngle(currentAxis,groundAxis);
            sword.transform.Rotate(Vector3.forward,localTurn*settle,Space.Self);
            var blade=Shape(sword);
            float handX=backHand!=null?Shape(backHand).center.x:core.center.x;
            Place(sword,handX+dir*blade.size.x*.47f,floor,settle);
            sword.transform.position+=Vector3.up*Mathf.Max(0,floor-Shape(sword).min.y);
        }
    }
}