using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Deterministic clip sampling: the same frame is rendered when playing or scrubbing backwards.
[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(1300)]
public sealed class BossClipEffects : MonoBehaviour
{
    public enum Style { Down, Up, Thrust, Spin, Punch, Dash, Dust, Hit, Death, Buff, Sand }
    public enum Anchor { Body, Weapon, Feet, Hitbox, WeaponTip, Fists, RearHand, FrontHand }
    public enum BuffKind { Legacy, Offense, Defense, Speed, Recovery }
    [Serializable] public class Cue
    {
        public float time, duration = .28f, angle, scale = 1;
        public Style style;
        public Anchor anchor = Anchor.Weapon;
        public Vector2 offset;
        public bool alignBlade, loop, weaponSide, backwards, groundContact, groundOrigin, motionOnly;
        public BuffKind buffKind;
        public MobEffects.Effect sheetOverride;
        public bool overridePlane, weaponBottom, bladeRay;
        public BossSlashSweepVisual.Plane plane;
        public Color tint=Color.white;
        public bool customSweep, pairedSheet, fitBody, nativeSheet, sweepBodyCenter, footLanding, frontArc, fourSheets, bodySting;
        public float verticalScale=1;
        public float sweepStart, sweepEnd, sweepAspect, sweepScale=1, sweepThickness=1;
        public Vector2 sweepOffset;
    }
    [Serializable] public class Track
    {
        public AnimationClip clip;
        public bool runtime;
        public Cue[] cues = Array.Empty<Cue>();
    }
    public Animator animator;
    public Transform body, weapon, feet;
    public BossEffects source;
    public Track[] tracks = Array.Empty<Track>();
    public bool runtimeEnabled;
    public MobEffects.Effect down, up, thrust, spin, punch, dash, dust, hit, death, buff, sand;
    public MobEffects.Effect buffOffense, buffDefense, buffSpeed, buffRecovery;
    public float pixelsPerUnit = 64;
    public int sortingOrder = 100;
    readonly Dictionary<MobEffects.Effect, Sprite[]> frames = new Dictionary<MobEffects.Effect, Sprite[]>();
    readonly HashSet<Sprite> owned = new HashSet<Sprite>();
    readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    readonly Dictionary<Cue, int> cueRenderers = new Dictionary<Cue, int>();
    readonly Dictionary<Cue, Vector3> contactPositions = new Dictionary<Cue, Vector3>();
    readonly Dictionary<Track, Track> motionTracks = new Dictionary<Track, Track>();
    readonly HashSet<Cue> soundedCues = new HashSet<Cue>();
    AnimationClip contactClip;
    float contactTime;
    public int VisibleCount => renderers.FindAll(r => r != null && r.enabled && r.sprite != null).Count;
    public bool OwnsCurrentAttack
    {
        get
        {
            if (!runtimeEnabled || !isActiveAndEnabled || animator == null || !animator.isActiveAndEnabled) return false;
            var info = animator.GetCurrentAnimatorClipInfo(0);
            foreach (var c in info) foreach (var track in tracks)
                if (track.clip == c.clip && track.runtime && c.weight > .5f) return true;
            return false;
        }
    }
    void LateUpdate()
    {
        if (!Application.isPlaying || !runtimeEnabled) return;
        if (animator == null || !animator.isActiveAndEnabled) { ClearVisuals(); return; }
        var info = animator.GetCurrentAnimatorClipInfo(0);
        AnimationClip clip = null; float weight = 0;
        foreach (var item in info) if (item.weight > weight) { clip = item.clip; weight = item.weight; }
        if (clip == null) { ClearVisuals(); return; }
        var state = animator.GetCurrentAnimatorStateInfo(0);
        float normalized = state.normalizedTime;
        float time = (clip.isLooping ? Mathf.Repeat(normalized, 1) : normalized) * clip.length;
        Sample(clip, time, true);
    }
    public void Configure(BossEffects fx)
    {
        source = fx;
        down = fx.attack; up = fx.upward; thrust = fx.horizontal; spin = fx.spin;
        punch = fx.punch; dash = fx.dash; dust = fx.chase; hit = fx.hit; death = fx.death;
        pixelsPerUnit = fx.pixelsPerUnit;
    }
    public Track Find(AnimationClip clip)
    { foreach (var t in tracks) if (t.clip == clip) return t; return null; }
    // Spin cues historically represented both a horizontal cut and a full rotation.
    // Pattern names and the reviewed stage-one motions distinguish them without changing cue serialization.
    public static bool IsHorizontalCut(BossEffects source,AnimationClip clip,Cue cue)
    {
        if(cue.style!=Style.Spin)return false;
        return source!=null && source.stage==1 || clip!=null && clip.name.IndexOf("Horizontal",StringComparison.OrdinalIgnoreCase)>=0;
    }
    public void Sample(AnimationClip clip, float time, bool runtime = false, bool supplementalOnly = false, bool suppressMovement = false)
    {
        var slashTrail=GetComponent<BossWeaponSlashTrail>();
        if(!runtime && slashTrail!=null)slashTrail.Sample(clip,time);
        if (clip != contactClip || time < contactTime) {soundedCues.Clear();contactPositions.Clear();foreach(var old in renderers)BossSlashSweepAnchor.Reset(old);}
        contactClip = clip; contactTime = time;
        if(runtime && clip.name.StartsWith("MainBoss5_skill1") && source!=null && source.GetComponent<Stage5_MainBoss>()?.OrbitSwordActive==true)
        { ClearVisuals(); return; }
        Track track = Find(clip);
        if (track == null) { ClearVisuals(); return; }
        bool motionMatched = BossMotionFXSettings.Applies(source, clip);
        if (motionMatched) track = MotionTrack(track);
        // Supplemental dust must never take ownership of the existing attack FX.
        if(runtime && !track.runtime) supplementalOnly = true;

        // A continuing cue must retain its anchor when an earlier overlapping cue ends.
        foreach(var old in renderers)if(old!=null){old.enabled=false;BossSlashSweepVisual.Hide(old); }
        float facing = transform.lossyScale.x < 0 ? -1 : 1;
        if (runtime && source != null)
        {
            var boss = source.GetComponent<MidBossController>();
            if (boss != null) facing = boss.FXDirection;
        }
        foreach (var cue in track.cues)
        {
            // Gallery movement is emitted once by the same foot-contact path as gameplay.
            if(suppressMovement && (cue.style==Style.Dash || cue.style==Style.Dust))continue;
            // Heavy slams emit ground contact only; keep their cues as timing markers.
            if(cue.style==Style.Down && source!=null && source.UsesHeavyWeapon())continue;
            if(MainBoss1Skill1Slash.Applies(source,clip) && cue.style==Style.Spin && Mathf.Abs(cue.time-2f)<.01f)continue;
            if (supplementalOnly && cue.style != Style.Buff && cue.style != Style.Sand && !(motionMatched && cue.motionOnly)) continue;
            if (runtime && clip.name.StartsWith("MidBoss 1") && cue.style != Style.Buff && cue.style != Style.Sand) continue;
            if((cue.style==Style.Spin || cue.style==Style.Down || cue.style==Style.Up) && slashTrail!=null && slashTrail.CoversImpact(clip,cue.time))continue;
            float age = time - cue.time;
            if(runtime && source != null && source.mainBoss && source.stage == 4
                && clip.name.ToLowerInvariant().Contains("skill3") && time >= cue.time
                && time < cue.time + cue.duration && cue.sheetOverride != null
                && cue.sheetOverride.sheet != null && cue.sheetOverride.sheet.name.StartsWith("impact_03")
                && soundedCues.Add(cue)) AudioManager.Instance?.PlayWorldSound(WorldSoundId.Boss4FistBump);
            if (age < -.0001f || age >= cue.duration) continue;
            MobEffects.Effect effect = cue.style == Style.Buff && cue.buffKind != BuffKind.Legacy
                ? BuffEffect(cue.buffKind) : GetEffect(cue.style);
            BossEffects.Kind motionKind = cue.style == Style.Up ? BossEffects.Kind.Up : cue.style == Style.Thrust ? BossEffects.Kind.Thrust
                : cue.style == Style.Spin ? BossEffects.Kind.Spin : cue.style == Style.Punch ? BossEffects.Kind.Punch : BossEffects.Kind.Down;
            if(motionMatched && cue.style <= Style.Punch && BossMotionFXSettings.Settings != null)
                effect = BossMotionFXSettings.Settings.Effect(motionKind, effect);
            if(cue.sheetOverride!=null && cue.sheetOverride.sheet!=null)effect=cue.sheetOverride;
            Sprite[] sheet = Frames(effect);
            if (sheet.Length == 0) continue;
            bool combat = cue.style <= Style.Punch;
            float fps = Mathf.Max(1, effect.fps) * (combat ? 1.5f : 1);
            bool slash = weapon!=null && (cue.style==Style.Down || cue.style==Style.Up || cue.style==Style.Spin
                || motionMatched && motionKind==BossEffects.Kind.Horizontal);
            float visualDuration=cue.duration;
            if(slash)
            {
                fps*=BossSlashSweepVisual.PlaybackSpeed;
                // Never hold the last sheet cell for the remainder of a long cue.
                // Sustained looping attacks retain their authored attack interval.
                if(!cue.loop)visualDuration=Mathf.Min(cue.duration/BossSlashSweepVisual.PlaybackSpeed,sheet.Length/fps);
                if(age>=visualDuration)continue;
            }
            int frame = Mathf.FloorToInt(Mathf.Max(0, age) * fps);
            frame = cue.loop ? frame % sheet.Length : Mathf.Min(frame, sheet.Length - 1);
            float cueFacing = cue.weaponSide && weapon != null && body != null
                ? (weapon.position.x >= body.position.x ? 1 : -1) : facing * (cue.backwards ? -1 : 1);
            if(!cueRenderers.TryGetValue(cue,out int slot))
            {slot=renderers.Count;cueRenderers.Add(cue,slot);}
            bool asting = cue.style==Style.Thrust && !cue.bladeRay && source!=null
                && (source.stage==2 && !source.mainBoss || source.stage==3 && source.mainBoss || source.stage==5);
            if(cue.bodySting || asting)
                frame=Mathf.Clamp(2+(cue.loop?Mathf.FloorToInt(age*fps)%4:Mathf.FloorToInt(age/cue.duration*4)),2,Mathf.Min(5,sheet.Length-1));
            if(asting && clip.name=="MainBoss3_Skill2")
                frame=Mathf.Clamp(3+Mathf.FloorToInt(age/cue.duration*3),3,Mathf.Min(5,sheet.Length-1));
            SpriteRenderer sr = Renderer(slot);
            sr.enabled = true; sr.sprite = sheet[frame];
            sr.flipX = effect.artFacesRight ? cueFacing < 0 : cueFacing > 0; sr.flipY = effect.flipY;
            sr.sortingLayerID = SortingLayer.NameToID("Front"); sr.sortingOrder = sortingOrder;
            Transform anchor = cue.anchor == Anchor.Weapon ? weapon : cue.anchor == Anchor.Feet ? feet : body;
            Vector3 position = anchor != null ? anchor.position : transform.position;
            if (cue.anchor == Anchor.Hitbox) position = source != null ? source.transform.position : transform.position;
            if(motionMatched && cue.style == Style.Spin && weapon != null)
            {
                var blade = weapon.GetComponent<SpriteRenderer>();
                position = blade != null ? blade.bounds.center : weapon.position;
            }
            if (cue.anchor == Anchor.Weapon && weapon != null)
            {
                var blade = weapon.GetComponent<SpriteRenderer>();
                if (blade != null && blade.sprite != null) position = blade.bounds.center;
            }
            if (cue.anchor == Anchor.Feet && (cue.style == Style.Dash || cue.style == Style.Dust) && source != null)
                position = source.MovementContact(cueFacing, cue.backwards);
            if (cue.anchor == Anchor.WeaponTip && weapon != null)
            {
                var blade = weapon.GetComponent<SpriteRenderer>();
                if (blade != null && blade.sprite != null)
                {
                    position = BossWeaponSlashAttachment.WorldTip(blade);
                }
            }
            if(cue.anchor==Anchor.Fists || cue.anchor==Anchor.RearHand || cue.anchor==Anchor.FrontHand)
            {
                SpriteRenderer a=null,b=null;
                foreach(var part in animator.GetComponentsInChildren<SpriteRenderer>(true))
                {if(part.name=="Hand_B")a=part;if(part.name=="Hand_F")b=part;}
                if(a!=null)position=BossEffects.VisibleBounds(a).center;
                if(cue.anchor==Anchor.FrontHand && b!=null)position=BossEffects.VisibleBounds(b).center;
                if(cue.anchor==Anchor.Fists && a!=null && b!=null)position=(BossEffects.PunchContactPoint(a,out _)+BossEffects.PunchContactPoint(b,out _))*.5f;
            }
            Vector2 offset = cue.offset + effect.offset;
            position += new Vector3(offset.x * facing, offset.y, 0);
            if (cue.anchor == Anchor.Feet && (cue.style == Style.Dash || cue.style == Style.Dust) && source != null)
                position = source.MovementContact(cueFacing, cue.backwards);
            if (cue.style == Style.Sand)
            {
#if UNITY_EDITOR
                if (!runtime && !cue.footLanding) position = PreviewContact(clip, cue.time, position,cue.weaponBottom);
#endif
                if(cue.footLanding)position=FootLandingPosition(position);
                if(runtime && cue.weaponBottom && weapon!=null)position=BossEffects.VisibleBottom(weapon.GetComponent<SpriteRenderer>());
                if (clip.name.StartsWith("MidBoss 1")) position.x -= .8f * (cue.groundOrigin ? facing : 1);
                if(!cue.footLanding && !cue.weaponBottom && (cue.groundContact || cue.groundOrigin || source!=null && source.UsesHeavyWeapon())) position.y = GroundHeight(position) + cue.offset.y;
                if (runtime && contactPositions.TryGetValue(cue, out var contact)) position = contact;
                else contactPositions[cue] = position;
            }
            if(combat && source!=null && source.mainBoss && source.stage==2)position.y+=.15f;
            sr.transform.position = position;
            float angle = cue.angle * facing;
            if(motionMatched && motionKind == BossEffects.Kind.Horizontal) angle = -90 * facing;
            if (cue.alignBlade && weapon != null)
            {
                Vector3 axis = weapon.TransformVector(Vector3.up);
                angle = Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg - (facing < 0 ? 180 : 0);
            }
            sr.transform.rotation = Quaternion.Euler(0, 0, angle);
            float multiplier = cue.style == Style.Death ? 1 : 1.5f;
            sr.transform.localScale = Vector3.one * Mathf.Max(.01f, effect.scale * cue.scale * multiplier);
            if(combat && weapon!=null && (source==null || !source.mainBoss || source.stage!=4))
                BossEffects.FitWeaponEffect(sr,weapon);
            if (cue.style == Style.Buff && cue.buffKind != BuffKind.Legacy)
            {
                Bounds bounds = cue.fitBody && body!=null && body.GetComponent<SpriteRenderer>()!=null ? BossEffects.VisibleBounds(body.GetComponent<SpriteRenderer>()) : BuffBounds();
                // Fit the full sheet canvas once, avoiding size pumping as particles converge.
                float height = Mathf.Max(.2f, sheet[0].rect.height / sheet[0].pixelsPerUnit);
                sr.transform.localScale = Vector3.one * Mathf.Max(.1f, bounds.size.y * .95f / height * cue.scale);
                sr.transform.position = bounds.center + new Vector3(cue.offset.x * facing, cue.offset.y, 0);
            }
            sr.transform.localScale=new Vector3(sr.transform.localScale.x,sr.transform.localScale.y*(cue.verticalScale>0?cue.verticalScale:1),1);
            if(combat && source!=null && source.stage==4 && source.mainBoss)
                sr.transform.localScale*=BossEffects.Main4AttackFXScale;
            if (cue.style == Style.Dash || cue.style == Style.Dust)
                BossEffects.AlignTrail(sr, position, cueFacing);
            // This contact cue places the original sheet's origin at the floor.
            // Other sand cues retain their existing bottom alignment.
            if (cue.style == Style.Sand && !cue.groundOrigin)
                sr.transform.position += Vector3.up * (position.y - BossEffects.VisibleBounds(sr).min.y);
            Color color = cue.style == Style.Buff && cue.buffKind != BuffKind.Legacy ? new Color(1,1,1,.8f) :
                cue.style == Style.Buff && (cue.sheetOverride==null || cue.sheetOverride.sheet==null) && !clip.name.StartsWith("MidBoss 1") ? new Color(.55f, .85f, 1, .55f) : Color.white;
            color.a *= Mathf.Clamp01((visualDuration - age) / (slash ? Mathf.Min(.035f,visualDuration*.18f) : Mathf.Min(.12f,cue.duration*.35f)));
            sr.color = color*cue.tint;
            if(cue.style==Style.Thrust && weapon!=null){if(cue.bodySting)BossWeaponThrustAttachment.ApplyBodySting(sr,weapon.GetComponent<SpriteRenderer>(),body);else BossWeaponThrustAttachment.Apply(sr,weapon.GetComponent<SpriteRenderer>(),source!=null && source.stage==4 && !source.mainBoss,cue.bladeRay,asting,clip.name=="MainBoss3_Skill2");}
            if(weapon!=null && (cue.style==Style.Down || cue.style==Style.Up || cue.style==Style.Spin
                || motionMatched && motionKind==BossEffects.Kind.Horizontal))
            {
                var plane=cue.style==Style.Spin ? (IsHorizontalCut(source,clip,cue)?BossSlashSweepVisual.Plane.Horizontal:BossSlashSweepVisual.Plane.Spin) : cue.style==Style.Up ? BossSlashSweepVisual.Plane.Up : BossSlashSweepVisual.Plane.Down;
                if(cue.overridePlane)plane=cue.plane;
                BossSlashSweepVisual.SweepPose? fixedPose=null;float reveal=Mathf.Clamp01(age/Mathf.Max(.001f,cue.duration)*3);
                if(slashTrail!=null && slashTrail.TryStationarySweep(clip,Mathf.Max(0,cue.time-.075f),cue.time+cue.duration*.65f,time,plane,out var path,out float growth))
                {fixedPose=path;reveal=growth;}
                BossSlashSweepAnchor.Apply(sr,weapon.GetComponent<SpriteRenderer>(),plane,cue,0,age,reveal,fixedPose,sheetOverride:cue.sheetOverride);
            }
        }
        if(source!=null && source.stage==2 && !source.mainBoss && weapon!=null)
        {
            var blade=weapon.GetComponent<SpriteRenderer>();
            if(blade!=null)foreach(var sr in renderers)if(sr!=null && sr.enabled)
            {sr.sortingLayerID=blade.sortingLayerID;sr.sortingOrder=blade.sortingOrder-1;}
        }
        foreach(var old in renderers)if(old!=null && !old.enabled)BossSlashSweepVisual.Hide(old,true);
    }
    Track MotionTrack(Track track)
    {
        if(motionTracks.TryGetValue(track, out var cached)) return cached;
        var cues = new List<Cue>(track.cues);
        if((track.clip.name == "MainBoss3_Skill2" || track.clip.name == "MainBoss3_Skill3") && !cues.Exists(c=>c.style==Style.Thrust && Mathf.Abs(c.time-(track.clip.name=="MainBoss3_Skill2"?1.38f:.42f))<.02f))
            cues.Add(new Cue { time=track.clip.name == "MainBoss3_Skill2" ? 1.38f : .42f,
                duration=.24f, style=Style.Thrust, anchor=Anchor.Weapon, alignBlade=true, motionOnly=true });
        if(track.clip.name.StartsWith("MainBoss5_"))
            foreach(var e in track.clip.events)
                if(e.stringParameter == "Attack.DashStart")
                    cues.Add(new Cue { time=e.time, duration=.24f, style=Style.Thrust, anchor=Anchor.Weapon, alignBlade=true });
        cached = new Track { clip=track.clip, runtime=track.runtime, cues=cues.ToArray() };
        motionTracks.Add(track, cached);
        return cached;
    }
    Vector3 FootLandingPosition(Vector3 fallback)
    {
        if(animator==null)return fallback;
        float lowest=float.PositiveInfinity;Vector3 result=fallback;
        foreach(var part in animator.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if(part.sprite==null || (part.name!="Foot_F" && part.name!="Foot_B"))continue;
            var b=BossEffects.VisibleBounds(part);if(b.min.y>=lowest)continue;
            lowest=b.min.y;result=new Vector3(b.center.x,b.min.y,fallback.z);
        }
        return result;
    }
    float GroundHeight(Vector3 contact)
    {
        var controller = source != null ? source.GetComponent<MidBossController>() : GetComponentInParent<MidBossController>();
#if UNITY_EDITOR
        if(controller!=null && UnityEditor.EditorUtility.IsPersistent(controller))controller=null;
#endif
        var collider = controller != null ? controller.GetComponent<Collider2D>() : null;
        float floor = collider != null ? collider.bounds.min.y : feet != null ? feet.position.y : contact.y;
        if(controller != null)
        {
            var hit = Physics2D.Raycast(new Vector2(contact.x, floor + .75f), Vector2.down, 1.5f, controller.wallLayer);
            if(hit.collider != null) return hit.point.y;
        }
        if(collider != null)return floor;
        if(feet != null)
        {
            var foot = feet.GetComponent<SpriteRenderer>();
            if(foot != null && foot.sprite != null) floor = BossEffects.VisibleBounds(foot).min.y;
        }
        return floor;
    }
#if UNITY_EDITOR
    // Evaluate the contact pose without changing the scene's currently sampled pose.
    Vector3 PreviewContact(AnimationClip clip, float time, Vector3 fallback,bool bottom=false)
    {
        if (weapon == null || animator == null) return fallback;
        var blade = weapon.GetComponent<SpriteRenderer>();
        if (blade == null || blade.sprite == null) return fallback;
        var chain = new List<Transform>();
        Transform root = animator.transform;
        for (Transform t = weapon; t != null && t != root; t = t.parent) chain.Add(t);
        Matrix4x4 matrix = root.localToWorldMatrix;
        var bindings = UnityEditor.AnimationUtility.GetCurveBindings(clip);
        for (int i = chain.Count - 1; i >= 0; i--)
        {
            Transform t = chain[i];
            string path = UnityEditor.AnimationUtility.CalculateTransformPath(t, root);
            Vector3 p = t.localPosition, e = t.localEulerAngles, scale = t.localScale;
            foreach (var binding in bindings)
            {
                if (binding.path != path || binding.type != typeof(Transform)) continue;
                string n = binding.propertyName;
                int axis = n.EndsWith(".x") ? 0 : n.EndsWith(".y") ? 1 : n.EndsWith(".z") ? 2 : -1;
                if (axis < 0) continue;
                float value = UnityEditor.AnimationUtility.GetEditorCurve(clip, binding).Evaluate(time);
                if (n.StartsWith("m_LocalPosition")) p[axis] = value;
                else if (n.StartsWith("m_LocalScale")) scale[axis] = value;
                else if (n.StartsWith("localEulerAngles")) e[axis] = value;
            }
            matrix *= Matrix4x4.TRS(p, Quaternion.Euler(e), scale);
        }
        if(bottom)return BossEffects.VisibleBottom(blade,matrix);
        Vector3 localTip=blade.transform.InverseTransformPoint(BossWeaponSlashAttachment.WorldTip(blade));
        return matrix.MultiplyPoint3x4(localTip);
    }
#endif
    MobEffects.Effect BuffEffect(BuffKind kind)
    {
        switch(kind)
        {
            case BuffKind.Offense: return buffOffense;
            case BuffKind.Defense: return buffDefense;
            case BuffKind.Speed: return buffSpeed;
            case BuffKind.Recovery: return buffRecovery;
            default: return buff;
        }
    }
    Bounds BuffBounds()
    {
        // Same visual bounds in scene preview and play, independent of physics collider size.
        bool found=false;Bounds result=new Bounds(body != null ? body.position : transform.position,Vector3.one);
        foreach(var sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if(sr.sprite==null || (sr.name!="Body" && sr.name!="Head" && sr.name!="Foot_F" && sr.name!="Foot_B"))continue;
            var bounds=BossEffects.VisibleBounds(sr);
            if(!found){result=bounds;found=true;}else result.Encapsulate(bounds);
        }
        return result;
    }
    MobEffects.Effect GetEffect(Style style)
    {
        switch (style)
        {
            case Style.Up: return up; case Style.Thrust: return thrust; case Style.Spin: return spin;
            case Style.Punch: return punch; case Style.Dash: return dash; case Style.Dust: return dust;
            case Style.Hit: return hit; case Style.Death: return death; case Style.Buff: return buff; case Style.Sand: return sand;
            default: return down;
        }
    }
    Sprite[] Frames(MobEffects.Effect effect)
    {
        if (effect == null) return Array.Empty<Sprite>();
        if (effect.frames != null && effect.frames.Length > 0) return effect.frames;
        if (frames.TryGetValue(effect, out var cached)) return cached;
        if (effect.sheet == null || effect.columns < 1) return Array.Empty<Sprite>();
        float width = effect.sheet.width / (float)effect.columns;
        var result = new Sprite[effect.columns];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = Sprite.Create(effect.sheet, new Rect(i * width, 0, width, effect.sheet.height),
                new Vector2(.5f, .5f), Mathf.Max(1, pixelsPerUnit), 0, SpriteMeshType.FullRect);
            result[i].hideFlags = HideFlags.HideAndDontSave; owned.Add(result[i]);
        }
        frames.Add(effect, result); return result;
    }
    SpriteRenderer Renderer(int index)
    {
        while (renderers.Count <= index)
        {
            var obj = new GameObject("Boss Clip FX (Temporary)") { hideFlags = HideFlags.HideAndDontSave };
            if (gameObject.scene.IsValid() && gameObject.scene.isLoaded) SceneManager.MoveGameObjectToScene(obj, gameObject.scene);
            renderers.Add(obj.AddComponent<SpriteRenderer>());
        }
        BossSlashSweepVisual.Hide(renderers[index]);
        return renderers[index];
    }
#if UNITY_EDITOR
    // Explicit ownership: hidden preview objects need not appear among scene roots.
    public System.Collections.Generic.IEnumerable<Transform> PreviewVisuals
    {
        get { foreach(var sr in renderers)if(sr!=null)yield return sr.transform; }
    }
#endif
    public void ClearVisuals()
    { foreach (var sr in renderers) if (sr != null) {sr.enabled = false;BossSlashSweepVisual.Hide(sr,true);} }
    public void Release()
    {
        foreach (var sr in renderers) if (sr != null) Dispose(sr.gameObject);
        contactPositions.Clear();
        motionTracks.Clear();cueRenderers.Clear();
        renderers.Clear(); foreach (var sprite in owned) if (sprite != null) Dispose(sprite);
        owned.Clear(); frames.Clear();
    }
    void OnDisable() { Release(); }
    void OnDestroy() { Release(); }
    static void Dispose(UnityEngine.Object obj)
    { if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj); }
}
