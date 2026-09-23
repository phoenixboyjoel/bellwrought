"""unfinished_anim - every clip of The Unfinished as a Blender 5.2 slotted Action (B4, F1-04).

Authoring model (see unfinished_rig): the arms and legs are driven by IK targets that live under
Root, so every pose is expressed in metres in the character's frame (facing -Y, left +X, up +Z):
    hand(side, pos, aim, roll)   wrist position, blade direction, roll about the blade
    foot(side, pos, pitch, yaw)  ankle position (world; planted feet stay put while Root lunges)
    spine(pelvis|spine1|spine2|chest|neck|head = (pitch_fwd, yaw_left, roll_left) degrees)
    root(x, y, z)                Root offset (planar part stripped at export per rootMotionPolicy)
    grip(None|"Vigil"|"Maul"|"Glaive")  second hand rides the weapon (IK on Grip_L_<W>)
Timing is never invented: attack beats come from bw_clips (ATTACK_CATALOG ticks at 60 Hz). A clip's
tick count and its contact window are the mechanical window and are never touched here; what this
file owns is the POSES inside that window and the SHAPE of the motion between them:
    0 -> entry pose, the body gathers into the load over one or two sub-beats while the weapon
    trails it, the wind-up hold is reached 3 ticks before the wind-up ends, the strike ACCELERATES
    out of the load into the contact-start pose, is CHECKED at contact (a short heavily decelerated
    bite instead of a dead held frame - the engine's hit-stop supplies the freeze, and only on a
    hit), works through to contact end, overshoots decelerating, then settles back to the stance at
    the last tick. Four readable beats (spec s11.8), no blur, no shake, nothing hidden.

    Wave F (F-2): the strike used to be LINEAR from the wind-up hold all the way to contact end -
    one constant angular velocity through the only four to six frames the player watches. It is now
    eased with the easing INTERPOLATION types, which is the part that was actually broken: Blender
    ignores `easing` on BEZIER and LINEAR keys (verified on 5.2.0 - a BEZIER key evaluates
    identically under AUTO / EASE_IN / EASE_OUT / EASE_IN_OUT), so the file's "BEZIER EASE_OUT"
    follow-through was never a deceleration, it was a symmetric auto-bezier. Only SINE / QUAD /
    CUBIC / QUART / QUINT / EXPO / CIRC / BACK honour easing, and those are what the swing uses now.

    Wave F (F-3): one archetype, three bodies. WEAPON_BODY re-expresses every archetype beat for the
    weapon actually being swung - a blade is struck from the shoulder with quiet hips, a maul from
    the hips with the whole torso and a braced landing, a glaive around a long lever with the body
    rotating under it - so `arch_overhead` is no longer six identical clips 6 cm apart.
The mantle is a baked secondary pass: the anchor's world velocity (travel + gait bob) sets a target
deflection, a spring-damper follower gives it lag/overshoot/settle, then 2 ticks of extra lag per link
down the chain (D-016 rejects runtime cloth chains; secondary motion is baked).
"""

import math

import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

from bw_pipeline import bw_actions, bw_clips
from unfinished_rig import P, SECOND_GRIP, V

D = math.radians
REST_AIM = Vector((0.0, -1.0, 0.0))
SPINE_BONES = ("Pelvis", "Spine_01", "Spine_02", "Chest", "Neck", "Head")
SPINE_KEYS = {"pelvis": "Pelvis", "spine1": "Spine_01", "spine2": "Spine_02", "chest": "Chest", "neck": "Neck", "head": "Head"}
GRIP_NAMES = tuple(SECOND_GRIP.keys())
MANTLE = ["Mantle_01", "Mantle_02", "Mantle_03", "Mantle_04"]
WEAPON_TOKEN = {"vigil": "Vigil", "maul": "Maul", "glaive": "Glaive"}


def nrm(v):
    v = Vector(v)
    return v.normalized() if v.length > 1e-9 else Vector((0, -1, 0))


def lerp(a, b, t):
    return a + (b - a) * t


def vlerp(a, b, t):
    return Vector(a).lerp(Vector(b), t)


# ---- the poser -----------------------------------------------------------------------------------

class Key:
    """One keyframe: the channels set on it. Positions in metres, angles in degrees."""

    def __init__(self, frame, interp="BEZIER", easing="AUTO"):
        self.frame = int(frame)
        self.interp = interp
        self.easing = easing
        self.channels = []
        self.root_offset = None

    def root(self, x=0.0, y=0.0, z=0.0):
        self.root_offset = Vector((x, y, z))
        self.channels.append(("root", (x, y, z)))
        return self

    def spine(self, **kw):
        for k, v in kw.items():
            self.channels.append(("spine", (SPINE_KEYS[k], tuple(v))))
        return self

    def hand(self, side, pos, aim, roll=0.0):
        self.channels.append(("hand", (side, Vector(pos), nrm(aim), float(roll))))
        return self

    def foot(self, side, pos, pitch=0.0, yaw=0.0):
        self.channels.append(("foot", (side, Vector(pos), float(pitch), float(yaw))))
        return self

    def grip(self, weapon):
        self.channels.append(("grip", weapon))
        return self

    def bone(self, name, pitch=0.0, yaw=0.0, roll=0.0):
        self.channels.append(("spine", (name, (pitch, yaw, roll))))
        return self


class Poser:
    def __init__(self, arm, subject):
        self.arm = arm
        self.subject = subject
        self.rest_rot = {b.name: b.matrix_local.to_3x3() for b in arm.data.bones}
        self.rest_head = {b.name: Vector(b.head_local) for b in arm.data.bones}
        self.act = None

    # -- clip lifecycle ----------------------------------------------------------------------
    def begin(self, name, ticks, loop):
        bw_actions.reset_pose(self.arm)
        # the name decides the exported loop flag (s13 `_loop` token); `loop` describes the authored motion
        self.act, self.slot = bw_actions.create_action(self.arm, name, 0, int(ticks), bw_clips.is_loop_name(name))
        self.ticks = int(ticks)
        self.loop = bool(loop)
        self.alias_of = getattr(self, "next_alias_of", None)
        self.next_alias_of = None
        self.prev_euler = {}
        self.styles = {}
        self.root_curve = {}
        self.last_root = Vector((0, 0, 0))
        return self.act

    def key(self, key):
        f = key.frame
        scene = bpy.context.scene
        scene.frame_set(f)
        root_off = key.root_offset if key.root_offset is not None else self.last_root
        for kind, data in key.channels:
            if kind == "root":
                self._key_root(f, Vector(data))
                self.last_root = Vector(data)
                self.root_curve[f] = Vector(data)
            elif kind == "spine":
                bone, (pitch, yaw, roll) = data
                self._key_world_rot(bone, f, self._rot_pyr(pitch, yaw, roll))
            elif kind == "hand":
                side, pos, aim, roll = data
                self._key_target("IK_Hand_%s" % side, f, pos, self._aim_rot(aim, roll), root_off=None)
            elif kind == "foot":
                side, pos, pitch, yaw = data
                rot = Matrix.Rotation(D(yaw), 3, "Z") @ Matrix.Rotation(D(pitch), 3, "X")
                self._key_target("IK_Foot_%s" % side, f, pos, rot, root_off=root_off)
            elif kind == "grip":
                self._key_grip(f, data)
        self.styles[f] = (key.interp, key.easing)

    def end(self, contact=None, policy="none", weapon=None, attack=None, extra=None, mantle=True, virtual_velocity=None,
            foot_plants=None):
        act = self.act
        self._apply_styles()
        if mantle:
            self._bake_mantle(virtual_velocity)
        # the movement curve is only consumed by the motor for clips whose Root travel is stripped
        curve = bw_actions.sample_bone_world_positions(self.arm, act, "Root") if policy != "none" else []
        plants = foot_plants if foot_plants is not None else self._foot_plants()
        hit = []
        if contact:
            hit = [{"frame": int(contact[0]), "event": "hitbox_on", "bones": ["wpn_base", "wpn_mid", "wpn_tip"]},
                   {"frame": int(contact[1]), "event": "hitbox_off"}]
        ext = {"weapon": weapon, "attackId": attack["attackId"] if attack else None}
        if self.alias_of:
            ext["aliasOf"] = self.alias_of
        if attack and attack.get("comboWindow"):
            ext["comboWindow"] = attack["comboWindow"]
        if extra:
            ext.update(extra)
        interrupts = []
        if attack and attack.get("comboWindow"):
            interrupts.append({"frames": list(attack["comboWindow"]), "kind": "combo"})
        if contact and not self.loop:
            interrupts.append({"frames": [int(contact[1]) + 1, self.ticks], "kind": "cancel_late"})
        meta = bw_actions.make_clip_meta(act.name, 0, self.ticks, root_motion_policy=policy, movement_curve=curve,
                                         foot_plants=plants, contact_window=contact, hitbox_events=hit,
                                         vfx_events=[{"frame": int(contact[0]), "socket": "wpn_tip", "event": "trail_start"},
                                                     {"frame": int(contact[1]), "socket": "wpn_tip", "event": "trail_end"}] if contact else [],
                                         sound_events=[{"frame": max(0, int(contact[0]) - 3), "event": "whoosh"}] if contact else [],
                                         interrupt_windows=interrupts, extra=ext)
        bw_actions.store_clip_meta(act, meta)
        bw_actions.reset_pose(self.arm)
        return {"name": act.name, "ticks": self.ticks, "loop": self.loop, "fcurves": bw_actions.fcurve_count(act),
                "keys": bw_actions.key_frame_range(act), "contact": contact, "plants": len(plants), "policy": policy}

    # -- channel implementations --------------------------------------------------------------
    def _rot_pyr(self, pitch, yaw, roll):
        return Matrix.Rotation(D(yaw), 3, "Z") @ Matrix.Rotation(D(pitch), 3, "X") @ Matrix.Rotation(D(roll), 3, "Y")

    def _aim_rot(self, aim, roll_deg):
        q = REST_AIM.rotation_difference(nrm(aim))
        r = Matrix.Rotation(D(roll_deg), 3, nrm(aim)) @ q.to_matrix()
        return r

    def _set_euler(self, bone, frame, q):
        pb = self.arm.pose.bones[bone]
        pb.rotation_mode = "XYZ"
        prev = self.prev_euler.get(bone)
        e = q.to_euler("XYZ", prev) if prev is not None else q.to_euler("XYZ")
        self.prev_euler[bone] = e.copy()
        pb.rotation_euler = e
        pb.keyframe_insert("rotation_euler", frame=frame)

    def _key_world_rot(self, bone, frame, r_world_delta):
        r_rest = self.rest_rot[bone]
        q = (r_rest.inverted() @ r_world_delta @ r_rest).to_quaternion()
        self._set_euler(bone, frame, q)

    def _key_root(self, frame, offset):
        pb = self.arm.pose.bones["Root"]
        pb.location = self.rest_rot["Root"].inverted() @ offset
        pb.keyframe_insert("location", frame=frame)

    def _key_target(self, bone, frame, pos, r_world_delta, root_off=None):
        r_rest = self.rest_rot[bone]
        world = Vector(pos)
        if root_off is not None:
            world = world - root_off
        pb = self.arm.pose.bones[bone]
        pb.location = r_rest.inverted() @ (world - self.rest_head[bone])
        pb.keyframe_insert("location", frame=frame)
        q = (r_rest.inverted() @ r_world_delta @ r_rest).to_quaternion()
        self._set_euler(bone, frame, q)

    def _key_grip(self, frame, weapon):
        pb_arm = self.arm.pose.bones["LowerArm_L"]
        pb_hand = self.arm.pose.bones["Hand_L"]
        free = 0.0 if weapon else 1.0
        for con, val in ((pb_arm.constraints["IK_Free"], free), (pb_hand.constraints["CopyRot_Free"], free)):
            con.influence = val
            con.keyframe_insert("influence", frame=frame)
        for w in GRIP_NAMES:
            val = 1.0 if weapon == w else 0.0
            for con in (pb_arm.constraints["IK_Grip%s" % w], pb_hand.constraints["CopyRot_Grip%s" % w]):
                con.influence = val
                con.keyframe_insert("influence", frame=frame)

    def _apply_styles(self):
        for fc in bw_actions.iter_fcurves(self.act, self.slot):
            is_influence = fc.data_path.endswith(".influence")
            for kp in fc.keyframe_points:
                f = int(round(kp.co[0]))
                interp, easing = self.styles.get(f, ("BEZIER", "AUTO"))
                if is_influence:
                    kp.interpolation = "CONSTANT"
                else:
                    kp.interpolation = interp
                    kp.easing = easing
            fc.update()

    # -- secondary motion + analysis -----------------------------------------------------------
    def _anchor_positions(self):
        """World path of the mantle's anchor (the head of Mantle_01) with the mantle still at rest, so the
        driving signal carries the chest's ROTATION and the gait bob, not just the chest origin's travel."""
        scene = bpy.context.scene
        pb = self.arm.pose.bones["Mantle_01"]
        out = []
        for f in range(0, self.ticks + 1):
            scene.frame_set(f)
            out.append((self.arm.matrix_world @ pb.matrix).translation.copy())
        return out

    @staticmethod
    def _follow(target, loop, stiff=0.22, drag=0.34, passes=4):
        """Second-order (spring-damper) follower over a frame sequence: the mantle chases `target` with
        lag, overshoots it and settles (|lambda| 0.81/frame, period ~13 frames = 0.22 s at 60 Hz). This is
        what turns the deflection into secondary MOTION - the first pass keyed the instantaneous velocity,
        so a run (constant velocity) pinned the mantle at a fixed streaming angle and it read as a rigid
        slab (measured 2026-09-06: run_loop mantle tip 0.343 m of travel over 37 frames, 6.4 deg of range).
        Loops are integrated over the true period (n-1 frames, since frame n-1 repeats frame 0) for as many
        passes as it takes the transient to die, so the result is periodic without a seam fix-up."""
        n = len(target)
        if n < 2:
            return list(target)
        period = (n - 1) if loop else n
        out = [0.0] * n
        p, v = target[0], 0.0
        for _r in range(passes if loop else 1):
            for f in range(period):
                v += stiff * (target[f] - p) - drag * v
                p += v
                out[f] = p
        if loop:
            out[n - 1] = out[0]
        return out

    def _bake_mantle(self, virtual_velocity=None, k=480.0, lag=2, damp=0.82, max_deg=64.0, bob=1800.0):
        pos = self._anchor_positions()
        n = self.ticks + 1
        vel = []
        for f in range(n):
            if self.loop:
                v = pos[f] - pos[(f - 1) % (n - 1)] if n > 1 else Vector((0, 0, 0))
            else:
                v = pos[f] - pos[f - 1] if f > 0 else Vector((0, 0, 0))
            if virtual_velocity is not None:
                v = v + Vector(virtual_velocity)
            vel.append(v)
        # per-frame target deflection (about X: back/forward, about Y: sideways). The gait's vertical bob
        # feeds the fore/aft target (a hem kicks out when the body drops and settles when it rises), which is
        # what puts the walk/run cycle into the cloth; the follower below supplies lag, overshoot and settle.
        tx, ty = [], []
        for f in range(n):
            sway = 3.0 * math.sin(2 * math.pi * f / max(1, (n - 1))) if self.loop else 0.0
            tx.append(max(-max_deg, min(max_deg, -k * vel[f].y - bob * vel[f].z + sway)))
            ty.append(max(-max_deg, min(max_deg, k * vel[f].x)))
        ax = self._follow(tx, self.loop)
        ay = self._follow(ty, self.loop)
        frames = sorted(set(list(range(0, self.ticks + 1, 2)) + [self.ticks]))
        for i, bone in enumerate(MANTLE):
            for f in frames:
                src = f - lag * i
                if self.loop:
                    src = src % (n - 1)
                else:
                    src = max(0, src)
                dx = ax[src] * (damp ** i)
                dy = ay[src] * (damp ** i)
                if i > 0:
                    src_p = f - lag * (i - 1)
                    src_p = src_p % (n - 1) if self.loop else max(0, src_p)
                    dx -= ax[src_p] * (damp ** (i - 1))
                    dy -= ay[src_p] * (damp ** (i - 1))
                r = Matrix.Rotation(D(dx), 3, "X") @ Matrix.Rotation(D(dy), 3, "Y")
                bpy.context.scene.frame_set(f)
                self._key_world_rot(bone, f, r)
        for fc in bw_actions.iter_fcurves(self.act, self.slot):
            if 'pose.bones["Mantle_' in fc.data_path:
                for kp in fc.keyframe_points:
                    kp.interpolation = "BEZIER"
                    kp.easing = "AUTO"
                fc.update()

    def _foot_plants(self, eps=0.02):
        scene = bpy.context.scene
        plants = []
        for side in ("L", "R"):
            pb = self.arm.pose.bones["IK_Foot_%s" % side]
            down = []
            for f in range(0, self.ticks + 1):
                scene.frame_set(f)
                z = (self.arm.matrix_world @ pb.matrix).translation.z
                down.append(z < eps + P["ankle"])
            start = None
            for f in range(0, self.ticks + 1):
                if down[f] and start is None:
                    start = f
                if (not down[f] or f == self.ticks) and start is not None:
                    end = f if down[f] else f - 1
                    if end >= start:
                        plants.append({"foot": "Foot_%s" % side, "frames": [start, end]})
                    start = None
        return plants


# ---- stances ------------------------------------------------------------------------------------
# hand: (wrist position, blade aim, roll); feet: ((x, y, 0), pitch, yaw); spine: (pitch, yaw, roll)

def foot_default(side):
    x = (P["hip_half"] + 0.02) * (1.0 if side == "L" else -1.0)
    return Vector((x, 0.0, P["ankle"]))


STANCES = {
    "unarmed": dict(
        hand_r=((-0.36, -0.12, 0.86), (0.05, -0.92, -0.38), 0), hand_l=((0.34, -0.10, 0.90), (0.0, -0.92, -0.38), 0), grip=None,
        chest=(2, 0, 0), pelvis=(0, 0, 0), spine1=(1, 0, 0), spine2=(1, 0, 0), head=(-2, 0, 0), root=(0, 0, -0.01),
        foot_l=((0.15, -0.06, P["ankle"]), 0, 4), foot_r=((-0.15, 0.04, P["ankle"]), 0, -6)),
    "vigil": dict(
        hand_r=((-0.30, -0.24, 0.90), (0.35, -0.72, -0.60), 0), hand_l=((0.30, -0.18, 0.96), (0.25, -0.88, -0.40), 0), grip=None,
        chest=(5, 10, 0), pelvis=(0, 8, 0), spine1=(1, 2, 0), spine2=(2, 2, 0), head=(-3, -8, 0), root=(0, 0, -0.03),
        foot_l=((0.18, -0.16, P["ankle"]), 0, 10), foot_r=((-0.17, 0.12, P["ankle"]), 0, -22)),
    "maul": dict(
        hand_r=((-0.24, -0.02, 0.86), (0.45, -0.30, 0.84), 0), hand_l=None, grip="Maul",
        chest=(6, -8, 0), pelvis=(0, -5, 0), spine1=(2, -2, 0), spine2=(2, -2, 0), head=(-4, 6, 0), root=(0, 0, -0.04),
        foot_l=((0.19, -0.18, P["ankle"]), 0, 12), foot_r=((-0.18, 0.12, P["ankle"]), 0, -24)),
    "glaive": dict(
        hand_r=((-0.20, -0.10, 0.88), (0.10, -0.42, 0.90), 0), hand_l=None, grip="Glaive",
        chest=(4, 6, 0), pelvis=(0, 4, 0), spine1=(1, 1, 0), spine2=(1, 1, 0), head=(-3, -4, 0), root=(0, 0, -0.03),
        foot_l=((0.16, -0.22, P["ankle"]), 0, 8), foot_r=((-0.17, 0.10, P["ankle"]), 0, -18)),
}


def stance_for(weapon):
    return STANCES[weapon or "unarmed"]


def apply_pose(k, st, root=None, chest=None, pelvis=None, head=None, spine1=None, spine2=None, hand_r=None, hand_l=None,
               foot_l=None, foot_r=None, grip="__stance__", lunge=None):
    """Write a full pose: stance fields overridden by the explicit arguments."""
    r = Vector(root if root is not None else st["root"])
    k.root(*r)
    k.spine(chest=chest or st["chest"], pelvis=pelvis or st["pelvis"], spine1=spine1 or st["spine1"], spine2=spine2 or st["spine2"],
            head=head or st["head"])
    hr = hand_r or st["hand_r"]
    k.hand("R", hr[0], hr[1], hr[2] if len(hr) > 2 else 0.0)
    g = st["grip"] if grip == "__stance__" else grip
    k.grip(g)
    hl = hand_l or st.get("hand_l")
    if hl is not None and g is None:
        k.hand("L", hl[0], hl[1], hl[2] if len(hl) > 2 else 0.0)
    elif g is not None:
        # Park the free target exactly ON the grip bone (SECOND_GRIP metres down the blade from the right
        # wrist) so switching the constraint influence does not move the hand. It used to park at a flat
        # 0.35 m, which is 0.21 m past the Vigil grip and 0.35 m short of the Glaive's - every influence
        # switch snapped the left hand that far (fix wave 2, defect 5).
        k.hand("L", Vector(hr[0]) + Vector(hr[1]).normalized() * SECOND_GRIP[g], hr[1], 0.0)
    fl = foot_l or st["foot_l"]
    fr = foot_r or st["foot_r"]
    k.foot("L", fl[0], fl[1], fl[2])
    k.foot("R", fr[0], fr[1], fr[2])
    return k


def spine_from_chest(chest):
    """spine1/spine2 for a pose whose chest comes from an archetype beat: the torso reads as one curve
    (s11.8), so the two mid-spine bones take a fixed share of the chest angles. Every pose built on an
    archetype beat must use this, or two poses that name the same beat still sit on different spines."""
    return (chest[0] * 0.3, chest[1] * 0.25, 0)


# ---- per-weapon body (F-3): one archetype, three bodies ----------------------------------------
# ATTACK_CHOREO maps 29 attacks onto 14 pose archetypes and the archetypes are SHARED across weapons:
# `arch_overhead` alone serves vigil.light3/heavy/charged and maul.light3/heavy/charged. Before Wave F
# the entire per-weapon difference for a shared archetype was the lunge distance and the root dip -
# a 30 kg hammer and a sword swung with the same keyframes, 6 cm apart.
#
# Every archetype beat is now read through weapon_beat(), which re-expresses the pose for the weapon
# that is actually swinging it. The archetype still owns the SHAPE of the arc (that is what makes a
# diagonal cut a diagonal cut); the weapon owns the body that drives it:
#
#   armPivot   the joint the arc is struck ABOUT, and armSwing how far the hands travel around it.
#              A blade is swung from the SHOULDER; a maul from the HIPS (the arms are a linkage, the
#              hips are the engine); a glaive from the CHEST, because the body turns under the pole.
#   chest / pelvis / head   (pitch, yaw) gains on the torso chain. The maul's hips are 3x the blade's
#              through the same archetype; the maul's head stays down on the target instead of
#              whipping with the shoulders.
#   load       bias added at the ANTICIPATION: where the weapon is gathered to and how far the body
#              counter-rotates under it. `root` is metres the body SINKS into the load.
#   drive      bias added through contact (25% at contact start, 65% at mid, 100% at contact end and
#              the follow-through). `root` is the braced landing - it decays back to stance height by
#              the last frame, so the clip still returns to the idle pose it is cross-faded out of.
#   lag        how far the weapon TRAILS the body through the wind-up (0 = they arrive together).
#              This is most of what mass looks like: the body braces first, the weapon arrives after.
#   coil       counter-rotation overshoot at the last gather beat, as a fraction of the stance->
#              anticipation swing, settled back out by the hold. "Settling into the load."
#   release    (time fraction, peak ratio) for ONE key inside the release - the wind-up hold to the
#              contact-start pose. The key's ARC fraction is solved from the ratio, not fixed, so the
#              busiest frame of the release is always `ratio` x what an even spread would give
#              whatever the window length. A fixed arc fraction does not survive: the same 0.18 that
#              is a 1.23x build over a 3-tick release is a 1.64x snap over a 2- or 4-tick one, and
#              the release lengths the catalog hands out run 2 to 5 ticks.
#   contact    the shape of the strike, as [(time fraction of the contact window, fraction of the arc
#              covered by then)]. Arc ABOVE time is a deceleration: the weapon crosses half its arc
#              in the first quarter or third of the window and grinds out the rest. A maul is
#              front-loaded hardest, a glaive least (a passing cut keeps its rate). Arc fraction 0.5
#              IS the archetype's `mid` pose where one exists, so the authored mid is keyed, not
#              approximated.
#
#              Release and contact are both carried by WHERE the keys are, not by an easing curve
#              inside a segment, because there is no room: the catalog puts contact 0.05 s after the
#              wind-up ends, so a release is three to five ticks, and a QUART EASE_IN over three
#              ticks is not an acceleration, it is one dead frame and one teleport (measured: it took
#              the maul heavy's tip from 60 to 147 m/s, over 2 m of travel between two frames). Key
#              placement gives the same velocity RATIO with a peak the player can still read.
#   entry / recover / haul / settle   key STYLES for the long segments outside the strike, where
#              easing has room to mean something: the body starts from rest, the weapon comes to
#              rest, the body then slowly overcomes its weight. Named easing INTERPOLATION types
#              only. Inside the strike the style is BEZIER, whose auto-clamped handles smooth through
#              the placed keys without overshooting and leave a hold with zero slope - which is the
#              acceleration out of the load, produced by the handles rather than claimed by a field
#              Blender ignores (it ignores `easing` on BEZIER and LINEAR keys entirely).
#   follow     how far past contact end the overshoot reaches, as a fraction of the recovery span.
#              A short follow-through makes the overshoot the FASTEST part of the clip, which is
#              backwards: the glaive heavy's tip was measured doing 51 m/s after contact end against
#              37 m/s through it. A heavy weapon carries further and takes longer to get there.
#   hold       how long the weapon lingers in the follow-through before the body hauls it back:
#              (fraction of the recovery span, fraction of the way home at that beat).
#
# Positions in metres, angles in degrees. Hand displacement is clamped (HAND_BODY_CLAMP) so no body
# changes an attack's reach by more than that - reach is a combat number and belongs to the catalog.

HAND_BODY_CLAMP = 0.15

WEAPON_BODY = {
    # Vigil Blade - 1.35 m, one-handed at rest. Struck from the shoulder, hips quiet, recovers fast.
    # This is the reference body: gains near 1.0, so the Vigil clips stay closest to what fix wave 2
    # measured and the contrast is carried by the other two.
    "vigil": dict(
        armPivot=(-0.20, 0.0, 1.49), armSwing=0.97,
        chest=(0.92, 0.95), pelvis=(0.60, 0.65), head=(1.05, 1.10),
        load=dict(chest=(-3, 0), pelvis=(-2, 0), head=(1, 0), hand=(0.0, 0.02, 0.03), root=-0.018),
        drive=dict(chest=(2, 0), pelvis=(0, 0), head=(0, 0), hand=(0.0, -0.02, 0.0), root=-0.015),
        lag=0.18, coil=0.10, release=(0.45, 1.20), contact=((0.33, 0.50), (0.64, 0.84)), follow=0.22,
        entry=("SINE", "EASE_IN"), recover=("SINE", "EASE_IN_OUT"), haul=("SINE", "EASE_IN"),
        settle=("SINE", "EASE_OUT"), hold=(0.35, 0.55)),
    # Grave Maul - 1.55 m, ~30 kg of iron on the end of it. Swung from the hips with the whole torso,
    # gathered high and behind, driven low, and LANDED: the recovery is the body catching up to a
    # weapon that has already stopped.
    "maul": dict(
        armPivot=(0.0, 0.0, 0.98), armSwing=1.09,
        chest=(1.28, 1.20), pelvis=(1.85, 1.70), head=(0.80, 0.70),
        load=dict(chest=(-9, 0), pelvis=(-8, 0), head=(5, 0), hand=(0.0, 0.07, 0.11), root=-0.060),
        drive=dict(chest=(7, 0), pelvis=(6, 0), head=(-3, 0), hand=(0.0, -0.03, -0.07), root=-0.075),
        lag=0.42, coil=0.26, release=(0.45, 1.25), contact=((0.28, 0.50), (0.60, 0.84)), follow=0.30,
        entry=("SINE", "EASE_IN"), recover=("SINE", "EASE_IN_OUT"), haul=("QUAD", "EASE_IN"),
        settle=("SINE", "EASE_OUT"), hold=(0.45, 0.25)),
    # Thorn Glaive - 2.25 m to the hook. A long lever: the hands travel a wide circle about the chest
    # and the BODY ROTATES UNDER IT, so the differentiator is yaw, not pitch. A passing cut is barely
    # checked at contact and keeps its rate all the way through the arc.
    "glaive": dict(
        armPivot=(0.0, 0.0, 1.30), armSwing=1.11,
        chest=(1.05, 1.40), pelvis=(1.10, 1.60), head=(0.95, 1.25),
        load=dict(chest=(-4, -7), pelvis=(-3, -9), head=(2, 4), hand=(0.05, 0.04, 0.02), root=-0.030),
        drive=dict(chest=(2, 9), pelvis=(2, 11), head=(-1, -5), hand=(-0.03, -0.02, 0.0), root=-0.022),
        lag=0.30, coil=0.20, release=(0.45, 1.14), contact=((0.40, 0.50), (0.70, 0.80)), follow=0.28,
        entry=("SINE", "EASE_IN"), recover=("SINE", "EASE_IN_OUT"), haul=("SINE", "EASE_IN"),
        settle=("SINE", "EASE_OUT"), hold=(0.40, 0.40)),
}

# how much of `load` / `drive` each beat carries
LOAD_WEIGHT = {"ant": 1.0, "c0": 0.0, "mid": 0.0, "c1": 0.0, "fol": 0.0}
DRIVE_WEIGHT = {"ant": 0.0, "c0": 0.30, "mid": 0.65, "c1": 1.0, "fol": 1.0}


def body_for(weapon):
    return WEAPON_BODY[weapon or "vigil"]


def as_hand(h):
    """Any hand triple - stance tuple or archetype A() - as (Vector pos, Vector aim, float roll)."""
    return (Vector(h[0]), Vector(h[1]), float(h[2]) if len(h) > 2 else 0.0)


def _ang(a, gain, bias, w):
    """One (pitch, yaw, roll) triple through a weapon's gains plus a weighted bias."""
    return (a[0] * gain[0] + bias[0] * w, a[1] * gain[1] + bias[1] * w, a[2] if len(a) > 2 else 0.0)


def weapon_beat(weapon, beat, phase):
    """One archetype beat, re-expressed for `weapon`. `phase` is ant | c0 | mid | c1 | fol."""
    b = body_for(weapon)
    lw, dw = LOAD_WEIGHT[phase], DRIVE_WEIGHT[phase]
    pos, aim, roll = as_hand(beat["hand_r"])
    pivot = Vector(b["armPivot"])
    moved = pivot + (pos - pivot) * b["armSwing"]
    moved = moved + Vector(b["load"]["hand"]) * lw + Vector(b["drive"]["hand"]) * dw
    delta = moved - pos
    if delta.length > HAND_BODY_CLAMP:
        moved = pos + delta.normalized() * HAND_BODY_CLAMP
    out = dict(beat)
    out["hand_r"] = (moved, aim, roll)
    for part in ("chest", "pelvis", "head"):
        out[part] = _ang(beat[part], b[part], (b["load"][part][0] * lw + b["drive"][part][0] * dw,
                                               b["load"][part][1] * lw + b["drive"][part][1] * dw), 1.0)
    if "hand_l" in beat and beat["hand_l"] is not None:
        lp, la, lr = as_hand(beat["hand_l"])
        out["hand_l"] = (lp + (moved - pos), la, lr)
    return out


def pose_beat(src):
    """A stance dict or an entry-pose dict as an archetype-shaped beat, so the wind-up sub-beats and
    the recovery settle can blend against it."""
    return dict(hand_r=as_hand(src["hand_r"]), chest=tuple(src["chest"]), pelvis=tuple(src["pelvis"]),
                head=tuple(src["head"]))


def arc_pose(c0b, midb, c1b, a):
    """The pose `a` of the way along the strike's arc. The arc runs c0 -> mid -> c1 when the archetype
    has a mid beat (so a = 0.5 IS the authored mid pose, keyed rather than approximated), and
    c0 -> c1 when it does not."""
    a = 0.0 if a < 0.0 else (1.0 if a > 1.0 else a)
    if midb is None:
        return beat_lerp(c0b, c1b, a)
    if a <= 0.5:
        return beat_lerp(c0b, midb, a / 0.5)
    return beat_lerp(midb, c1b, (a - 0.5) / 0.5)


def beat_lerp(a, b, t):
    """Blend two (already weapon-expressed) beats. Aim is renormalised, not slerped: the archetype
    beats are at most ~60 deg apart, where the two agree to well under a degree."""
    ap, aa, ar = as_hand(a["hand_r"])
    bp, ba, br = as_hand(b["hand_r"])
    out = dict(a)
    out["hand_r"] = (vlerp(ap, bp, t), nrm(vlerp(aa, ba, t)), lerp(ar, br, t))
    for part in ("chest", "pelvis", "head"):
        out[part] = tuple(lerp(a[part][i], b[part][i], t) for i in range(3))
    if a.get("hand_l") is not None and b.get("hand_l") is not None:
        lap, laa, lar = as_hand(a["hand_l"])
        lbp, lba, lbr = as_hand(b["hand_l"])
        out["hand_l"] = (vlerp(lap, lbp, t), nrm(vlerp(laa, lba, t)), lerp(lar, lbr, t))
    return out


def smoothstep(u):
    u = 0.0 if u < 0.0 else (1.0 if u > 1.0 else u)
    return u * u * (3 - 2 * u)


def gather_plan(ant_reach, body):
    """Wind-up sub-beats as [(frame, body fraction, coil fraction)]. A wind-up is not one pose: the
    body loads first and the weapon trails it in (hand fraction = body ** (1 + 2 * lag)), then the
    last beat counter-rotates PAST the anticipation and settles back into it at the hold.
    Short wind-ups get one beat or none - a charged release's gather already happened in the hold
    loop, and a 4-tick utility wind-up has no room for a sub-beat that would read."""
    if ant_reach >= 13:
        plan = [(0.34, 0.46, 0.0), (0.70, 0.88, body["coil"])]
    elif ant_reach >= 7:
        plan = [(0.52, 0.70, body["coil"])]
    else:
        return []
    out = []
    for frac, prog, coil in plan:
        f = int(round(ant_reach * frac))
        if f < 2 or f > ant_reach - 2 or (out and f <= out[-1][0] + 1):
            continue
        out.append((f, prog, coil))
    return out


# ---- attack archetypes ------------------------------------------------------------------------
# Each returns the beats dict: ant (wind-up hold), c0 (contact start), mid (optional), c1 (contact
# end), fol (overshoot). Every beat: hand_r=(pos, aim, roll), chest, pelvis, head, optional hand_l.

def A(pos, aim, roll=0.0):
    return (Vector(pos), Vector(aim), roll)


def arch_diag_cut(reach=1.0):
    return dict(
        ant=dict(hand_r=A((-0.40, 0.06, 1.52), (-0.35, 0.30, 0.89)), chest=(-6, -28, 4), pelvis=(0, -12, 0), head=(-4, 18, 0)),
        c0=dict(hand_r=A((-0.16, -0.42, 1.24), (0.32, -0.84, -0.44)), chest=(12, 14, -2), pelvis=(2, 8, 0), head=(4, -6, 0)),
        c1=dict(hand_r=A((0.14, -0.40, 0.80), (0.68, -0.52, -0.52)), chest=(16, 30, -6), pelvis=(4, 14, 0), head=(6, -14, 0)),
        fol=dict(hand_r=A((0.26, -0.20, 0.72), (0.76, -0.24, -0.60)), chest=(14, 34, -8), pelvis=(4, 16, 0), head=(4, -16, 0)))


def arch_return_cut():
    return dict(
        ant=dict(hand_r=A((0.18, -0.16, 0.74), (0.72, -0.40, -0.56)), chest=(10, 30, -6), pelvis=(2, 14, 0), head=(2, -14, 0)),
        c0=dict(hand_r=A((0.06, -0.42, 0.94), (0.42, -0.84, -0.34)), chest=(8, 10, 0), pelvis=(2, 6, 0), head=(2, -4, 0)),
        c1=dict(hand_r=A((-0.30, -0.36, 1.36), (-0.55, -0.64, 0.54)), chest=(2, -22, 4), pelvis=(0, -10, 0), head=(0, 12, 0)),
        fol=dict(hand_r=A((-0.42, -0.12, 1.56), (-0.62, -0.20, 0.76)), chest=(-2, -28, 6), pelvis=(0, -12, 0), head=(-2, 14, 0)))


def arch_overhead(two_hand=True, deep=False):
    zc1 = 0.72 if deep else 0.95
    return dict(
        ant=dict(hand_r=A((-0.16, 0.22, 1.66), (0.06, 0.62, 0.78)), chest=(-14, -6, 0), pelvis=(-2, -4, 0), head=(-10, 4, 0)),
        c0=dict(hand_r=A((-0.10, -0.36, 1.42), (0.05, -0.74, 0.67)), chest=(10, 0, 0), pelvis=(4, 0, 0), head=(6, 0, 0)),
        mid=dict(hand_r=A((-0.08, -0.52, 1.18), (0.05, -0.96, -0.28)), chest=(22, 2, 0), pelvis=(8, 0, 0), head=(10, 0, 0)),
        c1=dict(hand_r=A((-0.06, -0.50, zc1), (0.05, -0.58, -0.81)), chest=(30, 4, 0), pelvis=(12, 0, 0), head=(12, 0, 0)),
        fol=dict(hand_r=A((-0.06, -0.44, zc1 - 0.08), (0.05, -0.42, -0.90)), chest=(32, 4, 0), pelvis=(14, 0, 0), head=(10, 0, 0)),
        two_hand=two_hand)


def arch_horizontal():
    return dict(
        ant=dict(hand_r=A((-0.44, 0.12, 1.12), (-0.62, 0.52, 0.58)), chest=(2, -32, 0), pelvis=(0, -14, 0), head=(0, 20, 0)),
        c0=dict(hand_r=A((-0.32, -0.36, 1.06), (-0.34, -0.94, 0.0)), chest=(6, -8, 0), pelvis=(2, -4, 0), head=(2, 4, 0)),
        mid=dict(hand_r=A((-0.06, -0.46, 1.06), (0.30, -0.95, 0.0)), chest=(8, 14, 0), pelvis=(2, 6, 0), head=(2, -6, 0)),
        c1=dict(hand_r=A((0.24, -0.36, 1.06), (0.84, -0.54, 0.0)), chest=(8, 34, 0), pelvis=(2, 16, 0), head=(2, -18, 0)),
        fol=dict(hand_r=A((0.38, -0.12, 1.08), (0.92, 0.10, 0.0)), chest=(6, 40, 0), pelvis=(2, 18, 0), head=(2, -20, 0)))


def arch_backhand():
    return dict(
        ant=dict(hand_r=A((0.24, -0.10, 1.12), (0.70, -0.62, 0.34)), chest=(4, 30, 0), pelvis=(0, 14, 0), head=(0, -16, 0)),
        c0=dict(hand_r=A((0.12, -0.42, 1.06), (0.32, -0.95, 0.0)), chest=(6, 10, 0), pelvis=(2, 4, 0), head=(2, -4, 0)),
        mid=dict(hand_r=A((-0.14, -0.46, 1.06), (-0.30, -0.95, 0.0)), chest=(8, -12, 0), pelvis=(2, -6, 0), head=(2, 6, 0)),
        c1=dict(hand_r=A((-0.38, -0.34, 1.06), (-0.82, -0.56, 0.0)), chest=(8, -32, 0), pelvis=(2, -14, 0), head=(2, 16, 0)),
        fol=dict(hand_r=A((-0.46, -0.06, 1.10), (-0.92, 0.12, 0.16)), chest=(6, -38, 0), pelvis=(2, -16, 0), head=(2, 18, 0)))


def arch_thrust(high=False):
    z = 1.28 if high else 1.10
    return dict(
        ant=dict(hand_r=A((-0.32, 0.18, z - 0.04), (0.08, -0.99, 0.04)), chest=(-4, -16, 0), pelvis=(0, -8, 0), head=(-2, 8, 0)),
        c0=dict(hand_r=A((-0.16, -0.44, z), (0.05, -0.99, 0.0)), chest=(14, 4, 0), pelvis=(4, 2, 0), head=(4, 0, 0)),
        c1=dict(hand_r=A((-0.02, -0.62, z), (0.05, -0.99, 0.0)), chest=(18, 10, 0), pelvis=(6, 4, 0), head=(6, -2, 0)),
        fol=dict(hand_r=A((-0.06, -0.54, z - 0.04), (0.06, -0.98, -0.12)), chest=(16, 8, 0), pelvis=(6, 4, 0), head=(4, -2, 0)))


def arch_uppercut():
    return dict(
        ant=dict(hand_r=A((-0.28, 0.14, 0.72), (0.20, -0.30, -0.93)), chest=(8, -16, -4), pelvis=(4, -8, 0), head=(4, 8, 0)),
        c0=dict(hand_r=A((-0.22, -0.36, 0.80), (0.22, -0.94, -0.26)), chest=(4, -4, 0), pelvis=(2, -2, 0), head=(0, 2, 0)),
        c1=dict(hand_r=A((-0.14, -0.42, 1.30), (0.20, -0.62, 0.76)), chest=(-8, 8, 4), pelvis=(-2, 4, 0), head=(-8, -4, 0)),
        fol=dict(hand_r=A((-0.20, -0.20, 1.56), (0.10, -0.12, 0.99)), chest=(-12, 10, 6), pelvis=(-2, 4, 0), head=(-10, -4, 0)))


def arch_low_toll():
    return dict(
        ant=dict(hand_r=A((-0.36, 0.16, 0.74), (-0.30, 0.20, -0.93)), chest=(12, -22, -4), pelvis=(6, -10, 0), head=(4, 12, 0)),
        c0=dict(hand_r=A((-0.28, -0.32, 0.70), (0.12, -0.90, -0.42)), chest=(10, -6, 0), pelvis=(4, -2, 0), head=(2, 2, 0)),
        mid=dict(hand_r=A((-0.10, -0.42, 0.80), (0.42, -0.86, -0.28)), chest=(8, 10, 0), pelvis=(2, 4, 0), head=(0, -4, 0)),
        c1=dict(hand_r=A((0.06, -0.40, 0.92), (0.66, -0.70, 0.10)), chest=(6, 24, -2), pelvis=(2, 10, 0), head=(0, -10, 0)),
        fol=dict(hand_r=A((0.14, -0.28, 1.02), (0.74, -0.52, 0.34)), chest=(4, 28, -4), pelvis=(2, 12, 0), head=(0, -12, 0)))


def arch_sweep_wide():
    return dict(
        ant=dict(hand_r=A((-0.36, 0.22, 1.08), (-0.86, 0.48, 0.10)), chest=(2, -40, 0), pelvis=(0, -18, 0), head=(0, 24, 0)),
        c0=dict(hand_r=A((-0.34, -0.26, 1.04), (-0.62, -0.78, -0.10)), chest=(6, -16, 0), pelvis=(2, -8, 0), head=(2, 8, 0)),
        mid=dict(hand_r=A((-0.06, -0.44, 1.02), (0.28, -0.96, -0.08)), chest=(8, 14, 0), pelvis=(2, 6, 0), head=(2, -6, 0)),
        c1=dict(hand_r=A((0.26, -0.28, 1.02), (0.92, -0.32, -0.08)), chest=(8, 42, 0), pelvis=(2, 20, 0), head=(2, -22, 0)),
        fol=dict(hand_r=A((0.38, 0.02, 1.06), (0.80, 0.56, 0.0)), chest=(6, 50, 0), pelvis=(2, 22, 0), head=(2, -24, 0)))


def arch_pommel():
    return dict(
        ant=dict(hand_r=A((-0.30, -0.06, 1.14), (-0.20, 0.55, 0.81)), chest=(0, -10, 0), pelvis=(0, -4, 0), head=(0, 4, 0)),
        c0=dict(hand_r=A((-0.18, -0.40, 1.20), (-0.16, 0.50, 0.85)), chest=(10, 6, 0), pelvis=(4, 2, 0), head=(4, -2, 0)),
        c1=dict(hand_r=A((-0.12, -0.54, 1.20), (-0.16, 0.50, 0.85)), chest=(14, 10, 0), pelvis=(6, 4, 0), head=(6, -4, 0)),
        fol=dict(hand_r=A((-0.16, -0.46, 1.16), (-0.18, 0.40, 0.90)), chest=(12, 8, 0), pelvis=(4, 4, 0), head=(4, -4, 0)))


def arch_haft_check():
    return dict(
        ant=dict(hand_r=A((-0.34, 0.04, 1.02), (0.90, -0.20, 0.38)), chest=(-4, -8, 0), pelvis=(0, -4, 0), head=(-2, 4, 0)),
        c0=dict(hand_r=A((-0.24, -0.34, 1.08), (0.92, -0.30, 0.24)), chest=(14, 2, 0), pelvis=(6, 0, 0), head=(6, 0, 0)),
        c1=dict(hand_r=A((-0.18, -0.46, 1.10), (0.92, -0.32, 0.22)), chest=(18, 4, 0), pelvis=(8, 0, 0), head=(6, 0, 0)),
        fol=dict(hand_r=A((-0.22, -0.40, 1.08), (0.92, -0.28, 0.26)), chest=(14, 2, 0), pelvis=(6, 0, 0), head=(4, 0, 0)))


def arch_backhook():
    return dict(
        ant=dict(hand_r=A((-0.10, -0.24, 1.14), (0.02, -0.97, -0.24)), chest=(8, 2, 0), pelvis=(2, 0, 0), head=(4, 0, 0)),
        c0=dict(hand_r=A((-0.12, -0.16, 1.14), (0.02, -0.97, -0.24)), chest=(6, 0, 0), pelvis=(2, 0, 0), head=(2, 0, 0)),
        c1=dict(hand_r=A((-0.30, 0.22, 1.12), (0.02, -0.96, -0.28)), chest=(-8, -8, 0), pelvis=(-2, -4, 0), head=(-6, 4, 0)),
        fol=dict(hand_r=A((-0.34, 0.30, 1.10), (0.02, -0.95, -0.30)), chest=(-10, -10, 0), pelvis=(-2, -4, 0), head=(-6, 4, 0)))


def arch_hook_retreat():
    return dict(
        ant=dict(hand_r=A((-0.06, -0.36, 1.16), (0.04, -0.98, -0.20)), chest=(10, 4, 0), pelvis=(4, 0, 0), head=(4, 0, 0)),
        c0=dict(hand_r=A((-0.12, -0.22, 1.16), (0.06, -0.97, -0.24)), chest=(4, 0, 0), pelvis=(2, 0, 0), head=(0, 0, 0)),
        c1=dict(hand_r=A((-0.32, 0.26, 1.10), (0.12, -0.94, -0.32)), chest=(-12, -10, 0), pelvis=(-4, -4, 0), head=(-8, 6, 0)),
        fol=dict(hand_r=A((-0.36, 0.34, 1.06), (0.16, -0.92, -0.36)), chest=(-14, -12, 0), pelvis=(-4, -4, 0), head=(-8, 6, 0)))


def arch_lateral_pass():
    return dict(
        ant=dict(hand_r=A((-0.30, -0.20, 1.10), (-0.20, -0.96, -0.18)), chest=(6, -14, 0), pelvis=(2, -6, 0), head=(2, 6, 0)),
        c0=dict(hand_r=A((-0.16, -0.40, 1.08), (0.12, -0.98, -0.14)), chest=(8, 2, 0), pelvis=(2, 0, 0), head=(2, 0, 0)),
        mid=dict(hand_r=A((0.02, -0.42, 1.06), (0.50, -0.86, -0.10)), chest=(8, 18, 0), pelvis=(2, 8, 0), head=(2, -8, 0)),
        c1=dict(hand_r=A((0.22, -0.30, 1.04), (0.82, -0.56, -0.10)), chest=(8, 32, 0), pelvis=(2, 14, 0), head=(2, -14, 0)),
        fol=dict(hand_r=A((0.30, -0.16, 1.04), (0.88, -0.44, -0.14)), chest=(6, 34, 0), pelvis=(2, 14, 0), head=(2, -14, 0)))


def arch_crook_cast():
    """Glaive guard counter: hook in, side step, strike out."""
    return dict(
        ant=dict(hand_r=A((-0.24, -0.16, 1.18), (0.30, -0.94, -0.16)), chest=(4, 12, 0), pelvis=(0, 6, 0), head=(2, -6, 0)),
        c0=dict(hand_r=A((-0.14, -0.40, 1.12), (0.20, -0.96, -0.20)), chest=(10, 6, 0), pelvis=(4, 2, 0), head=(4, -2, 0)),
        mid=dict(hand_r=A((-0.30, -0.10, 1.10), (-0.10, -0.98, -0.16)), chest=(0, -8, 0), pelvis=(0, -4, 0), head=(0, 4, 0)),
        c1=dict(hand_r=A((-0.20, -0.44, 1.12), (-0.20, -0.96, -0.20)), chest=(14, -12, 0), pelvis=(6, -6, 0), head=(6, 6, 0)),
        fol=dict(hand_r=A((-0.22, -0.36, 1.10), (-0.16, -0.96, -0.22)), chest=(12, -10, 0), pelvis=(4, -4, 0), head=(4, 4, 0)))


def charged_hold_pose(weapon):
    """The resting beat of `<weapon>_charged_hold_loop` (its amp = 0 key), as apply_pose keywords.

    A charged release is entered from that loop and never from idle, so `charged_hold` and the release's
    frame 0 both read this one definition: move the hold's stance and the release's opener follows it.
    """
    st = stance_for(weapon)
    arch = arch_overhead(deep=True) if weapon != "glaive" else arch_thrust()
    # the SAME weapon-expressed anticipation beat the release's own wind-up reaches (F-3): without
    # this the hold would sit on the un-bodied archetype pose and the release would snap onto the
    # bodied one in its first frames, which is the fix-wave-2 defect class all over again.
    b = weapon_beat(weapon, arch["ant"], "ant")
    # spine_from_chest, the same rule beat() uses, so the hold sits on the same spine as the wind-up beat
    # it flows into; apply_pose would otherwise fall back to the STANCE's spine and the IK arms would
    # counter-rotate ~19 deg in one frame correcting for the moved shoulder.
    # The root carries the charge CROUCH plus the weapon's own gather (a maul is held lower than a
    # blade), and no planar weight shift: the hold exports with rootMotionPolicy "none" and the
    # release with "xz", so any planar offset here survives on the hold and is stripped from the
    # release, and the difference lands as a Root step at the cross-fade.
    spine = spine_from_chest(b["chest"])
    crouch = st["root"][2] - 0.05 + body_for(weapon)["load"]["root"]
    return dict(root=(0.0, 0.0, crouch), chest=b["chest"], pelvis=b["pelvis"], head=b["head"],
                spine1=spine, spine2=spine, hand_r=b["hand_r"], grip=WEAPON_TOKEN[weapon])


def art_stance_pose():
    """The resting beat of `unfinished_vigil_art_stance_loop` (its amp = 0 key), as apply_pose keywords.

    Both Vigil Art cuts fire out of that braced stance and never out of idle, so `art_stance_loop`
    and the cuts' frame 0 read this one definition: move the stance and the cuts' openers follow it.
    Spine is deliberately absent. The stance's chest is hand-authored rather than taken from an
    archetype beat, so spine_from_chest does not apply and both readers fall back through apply_pose
    to the Vigil stance's spine1/spine2 - the same spine, which is all the entry edge needs.
    The root carries the braced CROUCH only, no planar weight shift: the stance loop exports with
    rootMotionPolicy "none" and both cuts with "xz" (they lunge), so a planar offset here would
    survive on the loop, be stripped from the cuts and land as a 0.02 m Root step at the cross-fade.
    """
    st = stance_for("vigil")
    return dict(root=(0.0, 0.0, st["root"][2] - 0.04), chest=(-4, 14, 0), pelvis=(0, 8, 0), head=(-2, -10, 0),
                hand_r=((-0.16, -0.30, 1.24), (0.20, -0.30, 0.93), 0), grip="Vigil")


# ---- clip entry archetypes ---------------------------------------------------------------------
# A clip's frame 0 is its ENTRY pose and must match the pose the clip is actually entered FROM, so a
# runtime cross-fade has nothing to absorb. Idle is the entry for most attacks; this map names the
# exceptions, keyed by attackId:
#   "two_handed"    the Vigil Art cuts are entered from `vigil_art_stance_loop`, so frame 0 is that
#                   loop's resting pose (art_stance_pose) instead of the stance. Keeping the grip is
#                   all this branch used to do, which left both cuts opening 86.47 deg (LowerArm_R)
#                   and 0.0447 m from the stance they are actually entered from.
#   "charged_hold"  the charged releases are entered from `<w>_charged_hold_loop`, so frame 0 is that
#                   loop's resting pose (charged_hold_pose) instead of the stance.
ENTRY_DEFAULT = "idle"
ENTRY_ARCHETYPE = {
    "vigil.art.deflectcut": "two_handed",
    "vigil.art.timeoutcut": "two_handed",
    "vigil.charged": "charged_hold",
    "maul.charged": "charged_hold",
    "glaive.charged": "charged_hold",
}
# the name this map grew out of, kept for the fix-wave-2 reports that cite it; derived, so it cannot drift
ENTERED_TWO_HANDED = frozenset(k for k, v in ENTRY_ARCHETYPE.items() if v == "two_handed")


def entry_pose(entry, weapon):
    """The pose an entry archetype names, as apply_pose keywords, or None for `idle` (idle needs no
    override - apply_pose already writes the weapon stance)."""
    if entry == "charged_hold":
        return charged_hold_pose(weapon)
    if entry == "two_handed":
        return art_stance_pose()
    return None


# ---- attack table: attackId -> (archetype, options) --------------------------------------------
# options: lunge (m forward), step (rear foot steps with the lunge), two_hand (Vigil only), dip (root z)

ATTACK_CHOREO = {
    "vigil.light1": (arch_diag_cut, dict(lunge=0.20, dip=-0.02)),
    "vigil.light2": (arch_return_cut, dict(lunge=0.18, dip=-0.02)),
    "vigil.light3": (arch_overhead, dict(two_hand=True, lunge=0.32, step=True, dip=-0.05, deep=False)),
    "vigil.heavy": (arch_overhead, dict(two_hand=True, lunge=0.42, step=True, dip=-0.06, deep=True)),
    "vigil.charged": (arch_overhead, dict(two_hand=True, lunge=0.55, step=True, dip=-0.08, deep=True)),
    "vigil.dodgeattack": (arch_uppercut, dict(lunge=0.35, step=True, dip=-0.03)),
    "vigil.counter": (arch_thrust, dict(high=True, lunge=0.40, step=True, dip=-0.03)),
    "vigil.utility": (arch_pommel, dict(lunge=0.12, dip=-0.01)),
    "vigil.art.deflectcut": (arch_diag_cut, dict(lunge=0.45, step=True, dip=-0.04, two_hand=True)),
    "vigil.art.timeoutcut": (arch_return_cut, dict(lunge=0.30, step=True, dip=-0.03)),
    "maul.light1": (arch_low_toll, dict(lunge=0.22, dip=-0.04)),
    "maul.light2": (arch_backhand, dict(lunge=0.20, dip=-0.03)),
    "maul.light3": (arch_overhead, dict(lunge=0.36, step=True, dip=-0.08, deep=True)),
    "maul.heavy": (arch_overhead, dict(lunge=0.48, step=True, dip=-0.10, deep=True)),
    "maul.charged": (arch_overhead, dict(lunge=0.60, step=True, dip=-0.12, deep=True)),
    "maul.dodgeattack": (arch_uppercut, dict(lunge=0.36, step=True, dip=-0.05)),
    "maul.counter": (arch_horizontal, dict(lunge=0.40, step=True, dip=-0.05)),
    "maul.utility": (arch_haft_check, dict(lunge=0.30, step=True, dip=-0.02)),
    "glaive.light1": (arch_thrust, dict(lunge=0.30, step=True, dip=-0.02)),
    "glaive.light2": (arch_lateral_pass, dict(lunge=0.20, dip=-0.02)),
    "glaive.light3": (arch_sweep_wide, dict(lunge=0.60, step=True, dip=-0.04)),
    "glaive.heavy": (arch_sweep_wide, dict(lunge=0.45, step=True, dip=-0.05)),
    "glaive.charged": (arch_thrust, dict(lunge=0.70, step=True, dip=-0.04)),
    "glaive.dodgeattack": (arch_thrust, dict(lunge=0.40, step=True, dip=-0.03)),
    "glaive.counter": (arch_crook_cast, dict(lunge=0.0, side_step=0.50, dip=-0.03)),
    "glaive.utility": (arch_backhook, dict(lunge=0.0, dip=-0.02)),
    "glaive.art.part1": (arch_thrust, dict(lunge=0.45, step=True, dip=-0.03)),
    "glaive.art.part2": (arch_lateral_pass, dict(lunge=0.0, side_step=0.50, dip=-0.03)),
    "glaive.art.part3": (arch_hook_retreat, dict(lunge=-0.60, step=True, dip=-0.03)),
}


def attack_clip(pz, row, log, name=None):
    """Author one attack from its catalog row and choreography."""
    w = row["weapon"]
    st = stance_for(w)
    arch_fn, opt = ATTACK_CHOREO[row["attackId"]]
    kw = {k: opt[k] for k in ("two_hand", "deep", "high") if k in opt and k in arch_fn.__code__.co_varnames}
    arch = arch_fn(**kw)
    # F-3: the archetype owns the SHAPE of the arc; the weapon owns the body that drives it.
    body = body_for(w)
    beats = {p: weapon_beat(w, arch[p], p) for p in ("ant", "c0", "mid", "c1", "fol") if p in arch}
    two_hand = opt.get("two_hand", arch.get("two_hand", False)) if w == "vigil" else True
    grip = WEAPON_TOKEN[w] if two_hand else None
    name = name or bw_clips.clip_name(row["clip"], w, row["clip"].endswith("_loop"))
    T = row["ticks"]
    c0, c1 = row["contactWindow"]
    windup = row["windupTick"] if row["windupTick"] is not None else max(2, c0 - 4)
    lunge = float(opt.get("lunge", 0.0))
    side = float(opt.get("side_step", 0.0))
    dip = float(opt.get("dip", 0.0))
    step = bool(opt.get("step", False))
    pz.begin(name, T, False)
    base_root = Vector(st["root"])
    entry = ENTRY_ARCHETYPE.get(row["attackId"], ENTRY_DEFAULT)
    entry_from = entry_pose(entry, w)
    # A clip entered from a crouched pose (the charge hold, the braced Art stance) starts in that
    # crouch and RISES OUT of it across the wind-up instead of stepping up to stance height at the
    # first beat (which the planted feet used to absorb as a 23 deg Shin_L step). Every entry pose is
    # planar-free, so the movementCurve the motor consumes still starts at the origin.
    entry_dip = (entry_from["root"][2] - base_root.z) if entry_from else 0.0
    ant_reach = max(1, windup - 3)
    gather_beats = gather_plan(ant_reach, body)
    # The body SINKS into the load and drives back up through the strike. Vertical only, for the same
    # reason charged_hold_pose and art_stance_pose are planar-free: a planar offset here would survive
    # on a "none" clip and be stripped from an "xz" one, and the difference would land as a Root step.
    # Tied to gather_beats so a charged release - whose gather already happened in the hold loop, and
    # whose frame 0 is already crouched by entry_dip - does not sink twice.
    gather = body["load"]["root"] if gather_beats else 0.0
    brace = body["drive"]["root"]
    fol_t = min(T - 2, c1 + max(3, int(round((T - c1) * body["follow"]))))

    def root_at(t):
        # forward travel (-Y) grows from wind-up end to contact end, eased; lateral side-step likewise
        if t <= windup:
            u = 0.0
        elif t >= c1:
            u = 1.0
        else:
            u = (t - windup) / float(max(1, c1 - windup))
            u = u * u * (3 - 2 * u)
        dip_u = min(1.0, max(0.0, (t - windup * 0.5) / max(1.0, c1 - windup * 0.5)))
        z = base_root.z + dip * math.sin(math.pi * dip_u)
        if entry_dip:
            e = 1.0 - min(1.0, t / float(max(1, windup)))
            z += entry_dip * (e * e * (3 - 2 * e))
        if gather:
            if t <= windup:
                z += gather * smoothstep(t / max(1.0, windup * 0.75))
            else:
                z += gather * (1.0 - smoothstep((t - windup) / float(max(1, c1 - windup))))
        if brace:
            # the braced landing: deepens from contact start to contact end, lingers through the
            # follow-through, and is back at stance height by the last frame so the clip still ends
            # on the pose it is cross-faded out of
            if t <= c0:
                b = 0.0
            elif t <= c1:
                b = smoothstep((t - c0) / float(max(1, c1 - c0)))
            elif t <= fol_t:
                b = 1.0
            else:
                b = 1.0 - smoothstep((t - fol_t) / float(max(1, T - fol_t)))
            z += brace * b
        return Vector((side * u, -lunge * u, z))

    fl0 = Vector(st["foot_l"][0])
    fr0 = Vector(st["foot_r"][0])
    move = Vector((side, -lunge, 0.0))
    stepping = step and (abs(lunge) + abs(side) >= 0.25)
    # rear foot (R) steps with the lunge; retreating clips step the front foot back instead
    step_foot = "R" if lunge >= 0 else "L"
    fl_end = fl0 + move if (stepping and step_foot == "L") else fl0
    fr_end = fr0 + move if (stepping and step_foot == "R") else fr0
    if not stepping and (abs(lunge) + abs(side)) > 0.0:
        # short lunge: feet slide a third of the way (weight shift over planted feet)
        fl_end = fl0 + move * 0.35
        fr_end = fr0 + move * 0.35

    def feet(k, t):
        u = 0.0 if t <= windup else (1.0 if t >= c1 else (t - windup) / float(max(1, c1 - windup)))
        lift = math.sin(math.pi * u) * 0.10 if (stepping and 0.0 < u < 1.0) else 0.0
        pl = vlerp(fl0, fl_end, u)
        pr = vlerp(fr0, fr_end, u)
        if stepping and step_foot == "L":
            pl = pl + Vector((0, 0, lift))
        elif stepping:
            pr = pr + Vector((0, 0, lift))
        k.foot("L", pl, st["foot_l"][1] + (10 if lift > 0 and step_foot == "L" else 0), st["foot_l"][2])
        k.foot("R", pr, st["foot_r"][1] + (10 if lift > 0 and step_foot == "R" else 0), st["foot_r"][2])

    def beat(t, b, interp, easing, grip_at="__attack__"):
        k = Key(t, interp, easing)
        r = root_at(t)
        k.root(*r)
        spine = spine_from_chest(b["chest"])
        k.spine(chest=b["chest"], pelvis=b["pelvis"], head=b["head"], spine1=spine, spine2=spine)
        hr = b["hand_r"]
        k.hand("R", hr[0], hr[1], hr[2])
        gg = grip if grip_at == "__attack__" else grip_at
        k.grip(gg)
        if gg is None:
            hl = b.get("hand_l") or (Vector((0.28, -0.14, 1.02)), Vector((0.3, -0.9, -0.3)), 0.0)
            k.hand("L", hl[0], hl[1], hl[2])
        else:
            k.hand("L", Vector(hr[0]) + Vector(hr[1]).normalized() * SECOND_GRIP[gg], hr[1], 0.0)
        feet(k, t)
        pz.key(k)

    # Frame 0 is the clip's ENTRY pose: it matches the pose the clip is actually entered FROM, so a
    # runtime cross-fade has nothing to absorb. ENTRY_ARCHETYPE names which pose that is; idle is the
    # entry for every attack it does not list.
    #   idle          keep the STANCE's own grip rather than the attack's. The clips this changes are the
    #                 two-handed Vigil attacks (heavy, light_03), whose frame 0 used to snap the left hand
    #                 onto the hilt 47.8 deg away from the idle pose - the second hand now travels onto the
    #                 grip across the wind-up instead (fix wave 2, defect 5, measured on the exported FBX).
    #   two_handed    the Vigil Art cuts open on the braced Art stance loop's resting pose. They used to
    #                 open at the idle stance and only keep their grip, 86.47 deg (LowerArm_R) and
    #                 0.0447 m from the stance the deflect window actually hands them
    #                 (fix wave 2 follow-up 2).
    #   charged_hold  the charged releases open on the charged hold loop's resting pose. They used to open
    #                 at idle and then snap 150/170/97 deg (Hand_R) onto the wound-up pose inside four
    #                 frames, because the clip is entered from the hold and never from idle
    #                 (fix wave 2 follow-up).
    k = Key(0, *body["entry"])
    if entry_from:
        apply_pose(k, st, **dict(entry_from, root=root_at(0)))
    else:
        apply_pose(k, st, root=root_at(0))
    pz.key(k)

    # The gather (F-2): a wind-up is not one pose. maul.heavy used to reach its anticipation over 38
    # ticks as a single segment between two poses - no weight shift, no counter-rotation, no settle
    # into the load. The body now loads first and the WEAPON TRAILS IT IN (hand progress = body
    # progress ** (1 + 2*lag), so a maul's head is still a quarter of the way back when the hips are
    # already braced), and the last sub-beat counter-rotates past the anticipation and settles back
    # into it across the hold. Short wind-ups get one sub-beat or none; see gather_plan.
    src_beat = pose_beat(entry_from or st)
    # The two-handed Vigil attacks open on the one-hand idle carry and take the hilt during the
    # wind-up. Fix wave 2 moved that influence flip off frame 0; with a gather to travel across, the
    # free hand now REACHES the haft as an ordinary IK and the constraint switches at the hold, where
    # the target it switches to is the pose the hand is already in.
    entry_grip = entry_from.get("grip", st["grip"]) if entry_from else st["grip"]
    hands_travel = grip is not None and entry_grip != grip and st.get("hand_l") is not None
    for i, (gf, prog, coil) in enumerate(gather_beats):
        gb = beat_lerp(src_beat, beats["ant"], prog)
        hb = beat_lerp(src_beat, beats["ant"], prog ** (1.0 + 2.0 * body["lag"]))
        gb["hand_r"] = hb["hand_r"]
        if coil:
            for part in ("chest", "pelvis"):
                a0, a1 = src_beat[part], beats["ant"][part]
                gb[part] = tuple(gb[part][j] + (a1[j] - a0[j]) * coil for j in range(3))
        grip_at = "__attack__"
        if hands_travel:
            grip_at = None
            reach = min(1.0, prog * 1.30)
            hp, ha, _r = as_hand(st["hand_l"])
            tp = Vector(gb["hand_r"][0]) + Vector(gb["hand_r"][1]).normalized() * SECOND_GRIP[grip]
            gb["hand_l"] = (vlerp(hp, tp, reach), nrm(vlerp(ha, Vector(gb["hand_r"][1]), reach)), 0.0)
        beat(gf, gb, "SINE", "EASE_OUT" if i == len(gather_beats) - 1 else "EASE_IN_OUT", grip_at=grip_at)

    # The release: out of the hold and into contact. BEZIER's auto-clamped handles leave the held
    # pose with zero slope, and the interior key sits BEHIND the linear line, so the weapon builds
    # speed across the two to five ticks the catalog gives it instead of crossing the whole arc at
    # one rate. The interior key's arc is solved so the busiest frame is a fixed multiple of the even
    # spread - 1.25x for the maul, 1.14x for the glaive - which is an acceleration the player reads
    # rather than a number that happens to be gentle on one clip and a snap on the next.
    if windup > ant_reach:
        beat(ant_reach, beats["ant"], "LINEAR", "AUTO")       # reach the load and hold it...
    swing_deg = math.degrees(math.acos(max(-1.0, min(1.0, nrm(beats["ant"]["hand_r"][1]).dot(nrm(beats["c0"]["hand_r"][1]))))))
    tight = (c0 - windup) <= 3 and swing_deg >= 100.0
    if tight:
        # No room, and saying so is the honest answer. These are the clips whose catalog wind-up ends
        # three ticks or less before the active window opens while the blade still has to reverse
        # 100 deg or more (vigil.light1 139 deg/3, vigil.art.deflectcut 139 deg/2, maul.counter
        # 106 deg/3). Shaping a velocity profile across three frames of that does not read as
        # acceleration, it turns the middle frame into a ~1.9 m tip teleport - measured. The even
        # spread stays; the observation is recorded and reported instead of being animated around.
        beat(windup, beats["ant"], "LINEAR", "AUTO")
        log.info("release %-34s NO ROOM: %.0f deg of blade in %d tick(s); even spread kept"
                 % (row["attackId"], swing_deg, c0 - windup))
    else:
        beat(windup, beats["ant"], "BEZIER", "AUTO")          # ...then GO
        rel_t_frac, rel_ratio = body["release"]
        rel_n = c0 - windup
        if rel_n >= 2:
            rel_k = max(1, min(rel_n - 1, int(round(rel_n * rel_t_frac))))
            rel_arc = 1.0 - rel_ratio * (rel_n - rel_k) / float(rel_n)
            rel_arc = max(0.04, min(rel_arc, rel_k / float(rel_n) - 0.02))
            beat(windup + rel_k, beat_lerp(beats["ant"], beats["c0"], rel_arc), "BEZIER", "AUTO")

    # Contact (F-2). The strike used to cross its arc at one constant angular velocity: a LINEAR snap
    # into the contact-start pose, a dead 2-tick held frame, a LINEAR sweep to contact end. It now
    # arrives at its fastest ON the contact tick and decelerates through the window, and the
    # deceleration is carried by WHERE the keys are, not by an easing curve inside a segment - the
    # release is only three to five ticks, so any strong ease there is a teleport, and two EASE_OUT
    # segments in a row are a saw. The pose AT c0 is untouched, so the hit shape at the contact tick
    # is exactly the one the catalog window names. No dead frame: the engine's hit-stop supplies the
    # freeze, and only on a hit - a whiff should not stutter.
    span = c1 - c0
    midb = beats.get("mid") if span >= 6 else None
    beat(c0, beats["c0"], "BEZIER", "AUTO")
    keyed = set()
    for t_frac, arc_frac in body["contact"]:
        ct = c0 + max(1, int(round(span * t_frac)))
        if ct >= c1 or ct in keyed:
            continue
        keyed.add(ct)
        beat(ct, arc_pose(beats["c0"], midb, beats["c1"], arc_frac), "BEZIER", "AUTO")
    beat(c1, beats["c1"], *body["recover"])
    beat(fol_t, beats["fol"], *body["haul"])

    # The recovery is the body hauling the weapon back, and how long that takes is the weapon's: a
    # blade is already half home a third of the way through, a maul has barely started.
    hold_p, hold_q = body["hold"]
    settle_t = fol_t + int(round((T - fol_t) * hold_p))
    if fol_t + 1 < settle_t < T - 1:
        beat(settle_t, beat_lerp(beats["fol"], pose_beat(st), hold_q), *body["settle"])

    k = Key(T, "SINE", "EASE_IN_OUT")
    end_root = root_at(T)
    apply_pose(k, st, root=end_root, grip=grip, foot_l=(fl_end, st["foot_l"][1], st["foot_l"][2]), foot_r=(fr_end, st["foot_r"][1], st["foot_r"][2]))
    pz.key(k)
    policy = "xz" if (abs(lunge) > 1e-6 or abs(side) > 1e-6) else "none"
    return pz.end(contact=(c0, c1), policy=policy, weapon=w, attack=row,
                  extra={"windupTick": windup, "lunge": lunge, "sideStep": side})


# ---- non-attack clips ------------------------------------------------------------------------

def idle_loop(pz, weapon, name, T, meta_weapon="__same__"):
    st = stance_for(weapon)
    if meta_weapon == "__same__":
        meta_weapon = weapon
    pz.begin(name, T, True)
    for t, amp in ((0, 0.0), (T // 4, 1.0), (T // 2, 0.0), (3 * T // 4, -1.0), (T, 0.0)):
        k = Key(t, "SINE", "EASE_IN_OUT")
        c = st["chest"]
        hr = st["hand_r"]
        apply_pose(k, st, root=(st["root"][0], st["root"][1], st["root"][2] - 0.008 * abs(amp)),
                   chest=(c[0] + 1.5 * amp, c[1], c[2]), head=(st["head"][0] - 1.0 * amp, st["head"][1] + 1.5 * amp, st["head"][2]),
                   hand_r=(Vector(hr[0]) + Vector((0, 0, 0.012 * amp)), hr[1], hr[2]))
        pz.key(k)
    return pz.end(policy="none", weapon=meta_weapon)


def guard_poses(weapon):
    """Per-weapon guard pose set: (stance, guard, impact, perfect, broken, root_g)."""
    st = stance_for(weapon)
    if weapon == "vigil":
        guard = dict(hand_r=((-0.12, -0.40, 1.12), (0.55, -0.10, 0.83), 0), grip="Vigil", chest=(6, 0, 0), head=(2, 0, 0))
        impact = dict(hand_r=((-0.06, -0.26, 1.10), (0.60, -0.02, 0.80), 0))
        perfect = dict(hand_r=((-0.02, -0.56, 1.16), (0.42, -0.36, 0.83), 0))
        broken = dict(hand_r=((-0.44, -0.10, 0.84), (-0.70, -0.40, -0.58), 0), grip=None)
    elif weapon == "maul":
        guard = dict(hand_r=((-0.30, -0.36, 1.06), (0.94, -0.10, 0.32), 0), grip="Maul", chest=(8, 0, 0), head=(2, 0, 0))
        impact = dict(hand_r=((-0.28, -0.22, 1.04), (0.94, -0.06, 0.34), 0))
        perfect = dict(hand_r=((-0.26, -0.50, 1.10), (0.92, -0.20, 0.32), 0))
        broken = dict(hand_r=((-0.40, 0.06, 0.80), (0.70, 0.30, 0.65), 0), grip="Maul")
    else:
        guard = dict(hand_r=((-0.22, -0.34, 1.02), (0.62, -0.20, 0.76), 0), grip="Glaive", chest=(6, 4, 0), head=(2, 0, 0))
        impact = dict(hand_r=((-0.22, -0.20, 1.00), (0.64, -0.14, 0.75), 0))
        perfect = dict(hand_r=((-0.16, -0.48, 1.06), (0.56, -0.36, 0.75), 0))
        broken = dict(hand_r=((-0.38, 0.10, 0.82), (0.36, 0.30, 0.88), 0), grip="Glaive")
    root_g = (st["root"][0], st["root"][1], st["root"][2] - 0.03)
    return st, guard, impact, perfect, broken, root_g


def guard_clip(pz, weapon, clip, name, T):
    """One of guard_enter / guard_loop / guard_impact / deflect / guard_exit / guard_break (durations
    from bw_clips = B2 baseline seconds)."""
    st, guard, impact, perfect, broken, root_g = guard_poses(weapon)

    def gpose(k, hand=None, chest=None, head=None, root=None, grip="__g__", feet=None):
        gr = guard["grip"] if grip == "__g__" else grip
        apply_pose(k, st, root=root or root_g, chest=chest or guard["chest"], head=head or guard["head"],
                   hand_r=hand or guard["hand_r"], grip=gr, foot_l=feet[0] if feet else None, foot_r=feet[1] if feet else None)

    if clip == "guard_enter":
        # 2 ticks: the guard pose is reached at the last frame (= B2 guardEnterTicks); protection is from acceptance
        pz.begin(name, T, False)
        k = Key(0, "LINEAR"); apply_pose(k, st); pz.key(k)
        k = Key(T, "BEZIER", "EASE_OUT"); gpose(k); pz.key(k)
        return pz.end(weapon=weapon, extra={"guardReadyTick": T})
    if clip == "guard_loop":
        pz.begin(name, T, True)
        for t, amp in ((0, 0.0), (T // 2, 1.0), (T, 0.0)):
            k = Key(t, "SINE", "EASE_IN_OUT")
            gpose(k, root=(root_g[0], root_g[1], root_g[2] - 0.006 * amp))
            pz.key(k)
        return pz.end(weapon=weapon)
    if clip == "guard_impact":
        # 7 ticks: recoil reached at tick 2, held to tick 4, back to guard at the end
        pz.begin(name, T, False)
        k = Key(0, "LINEAR"); gpose(k); pz.key(k)
        k = Key(2, "LINEAR"); gpose(k, hand=impact["hand_r"], chest=(-6, 0, 0), head=(-6, 0, 0), root=(0, 0.06, root_g[2] - 0.02)); pz.key(k)
        k = Key(4, "BEZIER", "EASE_IN_OUT"); gpose(k, hand=impact["hand_r"], chest=(-4, 0, 0), head=(-4, 0, 0), root=(0, 0.05, root_g[2] - 0.02)); pz.key(k)
        k = Key(T, "BEZIER"); gpose(k); pz.key(k)
        return pz.end(weapon=weapon, extra={"impactTick": 2})
    if clip == "deflect":
        # 13 ticks: snap out at tick 2 (LINEAR), hold the deflection frame to tick 6, ease back
        pz.begin(name, T, False)
        k = Key(0, "LINEAR"); gpose(k); pz.key(k)
        k = Key(2, "LINEAR"); gpose(k, hand=perfect["hand_r"], chest=(12, 4, 0), head=(6, 0, 0), root=(0, -0.05, root_g[2] - 0.02)); pz.key(k)
        k = Key(6, "BEZIER", "EASE_OUT"); gpose(k, hand=perfect["hand_r"], chest=(12, 4, 0), head=(6, 0, 0), root=(0, -0.05, root_g[2] - 0.02)); pz.key(k)
        k = Key(T, "BEZIER", "EASE_IN_OUT"); gpose(k); pz.key(k)
        return pz.end(weapon=weapon, extra={"deflectTick": 2})
    if clip == "guard_exit":
        pz.begin(name, T, False)
        k = Key(0, "BEZIER", "EASE_IN"); gpose(k); pz.key(k)
        k = Key(T, "BEZIER"); apply_pose(k, st); pz.key(k)
        return pz.end(weapon=weapon)
    if clip == "guard_break":
        pz.begin(name, T, False)
        fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
        k = Key(0, "LINEAR"); gpose(k); pz.key(k)
        k = Key(4, "BEZIER", "EASE_OUT")
        gpose(k, hand=broken["hand_r"], chest=(-18, -10, 6), head=(-14, 6, 0), root=(0, 0.16, root_g[2] - 0.06), grip=broken["grip"],
              feet=((fl0, 0, st["foot_l"][2]), (fr0 + Vector((0, 0.30, 0.08)), 12, st["foot_r"][2])))
        pz.key(k)
        k = Key(12, "BEZIER", "EASE_IN_OUT")
        gpose(k, hand=broken["hand_r"], chest=(-22, -12, 8), head=(-16, 8, 0), root=(0, 0.28, root_g[2] - 0.08), grip=broken["grip"],
              feet=((fl0, 0, st["foot_l"][2]), (fr0 + Vector((0, 0.42, 0.0)), 0, st["foot_r"][2])))
        pz.key(k)
        k = Key(40, "BEZIER", "EASE_IN_OUT")
        gpose(k, hand=broken["hand_r"], chest=(-10, -8, 4), head=(-6, 4, 0), root=(0, 0.30, root_g[2] - 0.04), grip=broken["grip"],
              feet=((fl0 + Vector((0, 0.22, 0)), 0, st["foot_l"][2]), (fr0 + Vector((0, 0.42, 0.0)), 0, st["foot_r"][2])))
        pz.key(k)
        k = Key(T, "BEZIER", "EASE_IN_OUT")
        apply_pose(k, st, root=(0, 0.30, st["root"][2]), foot_l=(fl0 + Vector((0, 0.30, 0)), 0, st["foot_l"][2]), foot_r=(fr0 + Vector((0, 0.30, 0)), 0, st["foot_r"][2]))
        pz.key(k)
        return pz.end(policy="xz", weapon=weapon, extra={"staggerMetres": 0.30})
    raise ValueError("unknown guard clip %r" % clip)


def charged_hold(pz, weapon, name, T):
    """The charge stance loop. Its amp = 0 beat is `charged_hold_pose(weapon)`, which the matching
    `<weapon>_heavy_charged` release also opens on, so the hold -> release cross-fade has no step."""
    st = stance_for(weapon)
    base = charged_hold_pose(weapon)
    rt, ch, hr = base["root"], base["chest"], base["hand_r"]
    pz.begin(name, T, True)
    for t, amp in ((0, 0.0), (T // 4, 1.0), (T // 2, 0.0), (3 * T // 4, -1.0), (T, 0.0)):
        k = Key(t, "SINE", "EASE_IN_OUT")
        apply_pose(k, st, root=(rt[0], rt[1], rt[2] - 0.006 * abs(amp)), chest=(ch[0] - 1.0 * amp, ch[1], ch[2]),
                   pelvis=base["pelvis"], head=base["head"], spine1=base["spine1"], spine2=base["spine2"],
                   hand_r=(Vector(hr[0]) + Vector((0.006 * amp, 0, 0.01 * amp)), hr[1], hr[2]), grip=base["grip"])
        pz.key(k)
    return pz.end(weapon=weapon)


def equip_clip(pz, weapon, name, T):
    st = stance_for(weapon)
    un = STANCES["unarmed"]
    pz.begin(name, T, False)
    k = Key(0, "BEZIER", "EASE_IN"); apply_pose(k, un); pz.key(k)
    k = Key(T // 3, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, un, hand_r=((-0.40, -0.30, 1.30), (0.0, -0.40, 0.92), 0), chest=(8, -12, 0), head=(-6, 8, 0), grip=None)
    pz.key(k)
    k = Key(2 * T // 3, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, hand_r=((-0.26, -0.20, 1.12), (0.2, -0.60, 0.77), 0), chest=(4, 0, 0))
    pz.key(k)
    k = Key(T, "BEZIER"); apply_pose(k, st); pz.key(k)
    return pz.end(weapon=weapon, extra={"weaponVisibleTick": T // 3})


WALK_STRIDE = {"n": 1.50, "diag": 1.30, "side": 1.10}   # metres travelled per full cycle
RUN_STRIDE = 2.30


def locomotion(pz, name, T, direction, stride, bob=0.03, lean=6.0, weapon="vigil", run=False):
    """In-place gait: feet cycle along `direction` (world XY unit), Root bobs, torso counter-rotates,
    right hand keeps the one-hand Vigil carry, left arm swings opposite the left leg.
    `stride` = metres the body advances per full cycle: each foot slides stride/2 during its stance
    half (from +stride/4 ahead to -stride/4 behind), two stances per cycle. The clip is in place;
    the motor moves the character, so B2 should scale playback by speed / speedMetresPerSecond."""
    st = stance_for(weapon)
    d = Vector((direction[0], direction[1], 0.0)).normalized()
    fl0, fr0 = foot_default("L"), foot_default("R")
    lift = 0.14 if run else 0.10
    pz.begin(name, T, True)
    steps = 8
    for i in range(steps + 1):
        t = int(round(T * i / steps))
        ph = i / float(steps)

        def foot_pos(base, phase):
            p = phase % 1.0
            if p < 0.5:      # stance: ahead -> behind, linear (no slide against the ground)
                s = 0.5 - p / 0.5
                return base + d * (s * stride * 0.5), 0.0
            s = -0.5 + (p - 0.5) / 0.5
            z = math.sin(math.pi * (p - 0.5) / 0.5) * lift
            return base + d * (s * stride * 0.5), z
        pl, zl = foot_pos(fl0, ph)
        pr, zr = foot_pos(fr0, ph + 0.5)
        pitch_l = 0.0 if zl <= 0 else (25.0 if (ph % 1.0) < 0.75 else -15.0)
        pitch_r = 0.0 if zr <= 0 else (25.0 if ((ph + 0.5) % 1.0) < 0.75 else -15.0)
        cyc = math.cos(4 * math.pi * ph)
        sw = math.sin(2 * math.pi * ph)
        hr = st["hand_r"]
        k = Key(t, "BEZIER", "AUTO")
        apply_pose(k, st,
                   root=(0.0, 0.0, st["root"][2] - 0.02 + bob * 0.5 * cyc),
                   chest=(lean + 2 * cyc, -8.0 * sw * (1.0 if abs(d.y) > 0.5 else 0.4), 3.0 * sw),
                   pelvis=(2, 6.0 * sw, -4.0 * sw), spine1=(1, 1.0 * sw, 0), spine2=(1, 1.0 * sw, 0), head=(-lean * 0.5, 4.0 * sw, -1.5 * sw),
                   hand_r=(Vector(hr[0]) + Vector((0, 0.06 * sw, 0.02 * cyc)), hr[1], hr[2]),
                   hand_l=((0.30, -0.12 - 0.18 * sw, 0.96 + 0.05 * abs(sw)), (0.2, -0.9, -0.35 - 0.3 * sw), 0),
                   foot_l=(Vector((pl.x, pl.y, P["ankle"] + zl)), pitch_l, 6), foot_r=(Vector((pr.x, pr.y, P["ankle"] + zr)), pitch_r, -6),
                   grip=None)
        pz.key(k)
    speed = stride / (T / 60.0)
    return pz.end(policy="none", weapon=None, virtual_velocity=d * (speed / 60.0),
                  extra={"metersPerCycle": stride, "direction": [round(d.x, 3), round(d.y, 3)], "speedMetresPerSecond": round(speed, 3)})


def turn_clip(pz, name, T, sign):
    st = stance_for("vigil")
    fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
    outer, inner = ("R", "L") if sign > 0 else ("L", "R")
    pz.begin(name, T, False)
    k = Key(0, "BEZIER", "EASE_IN"); apply_pose(k, st); pz.key(k)
    k = Key(T // 2, "BEZIER", "EASE_IN_OUT")
    lift = Vector((0, 0, 0.08))
    apply_pose(k, st, chest=(st["chest"][0], st["chest"][1] + 18 * sign, 0), head=(st["head"][0], st["head"][1] + 22 * sign, 0),
               foot_l=((fl0 + lift) if outer == "L" else fl0, 12 if outer == "L" else 0, st["foot_l"][2] + 20 * sign),
               foot_r=((fr0 + lift) if outer == "R" else fr0, 12 if outer == "R" else 0, st["foot_r"][2] + 20 * sign))
    pz.key(k)
    k = Key(T, "BEZIER"); apply_pose(k, st); pz.key(k)
    return pz.end(weapon=None, extra={"turnDegrees": 90 * sign})


# ---- the roll (J1, Wave J) ----------------------------------------------------------------------
# Joel, after Wave H: "The rolls dont feel great still. I want to really ROLL." The window was not the
# problem (Wave H put it on tick 0, which is DS3's own value and is not touched here). THE BODY was.
#
# What the clip did before, measured off its own keyframes: the deepest pose was `chest 38 deg, root
# -0.16 m, feet lifted 0.16 m` held for nine ticks. That is a CROUCH AND A SLIDE. The silhouette never
# left upright, nothing ever went over, and the only thing that said "roll" was 2.58 m of motor travel
# underneath a body that stayed standing. There was also a real defect: the tick-6 key planted the feet
# in world space while the authored root was already 3.35 x (1 - (1-6/29)^3) = 1.678 m along, and the
# exporter zeroes the planar Root curve (rootMotionPolicy "xz"), so what shipped was a 1.68 m LEG
# STRETCH for twelve ticks - the legs trailing a metre and a half behind the body, then snapping forward.
#
# What it does now: ONE FULL REVOLUTION about the horizontal axis perpendicular to the travel direction,
# authored on the Root bone, with the body folding into a tuck and coming out of it. Three rules make it
# a roll rather than a cartwheel, and each one is arithmetic rather than taste:
#
#  1. THE REVOLUTION IS LOCKED TO THE MOTOR'S OWN TRAVEL CURVE. theta(t) = 360 x Progress(t, e) with the
#     same Progress (MotionSpec.Progress, Scripts/Combat/CombatTypes.cs), the same travel window and the
#     same exponent the runtime uses. A wheel whose rotation and translation share one curve never slips,
#     and a body that slips is exactly the "slide" this clip was. CORROBORATION that the numbers were
#     already right: 2.58 m in one revolution implies a rolling radius of 2.58 / (2*pi) = 0.411 m, which
#     is a real tucked-human radius. The authored travel and one revolution agree without being fitted.
#  2. THE PIVOT IS THE PELVIS, NOT THE FLOOR. The Root bone's head sits on the ground, so spinning it
#     about itself is a cartwheel: the pelvis would swing 0.98 m ahead of the capsule at quarter-roll and
#     0.98 m behind it at three-quarters, and the body would visibly travel BACKWARDS between ticks 11
#     and 19. The clip therefore carries a planar Root term of -ROLL_PIVOT_Z x sin(theta) x direction,
#     which is exactly the pivot's own swing cancelled, nets to zero at both ends and peaks at 0.98 m.
#     That is why rootMotionPolicy is "none" and not "xz": it is not travel - the motor still owns every
#     metre the player covers - it is the body's turning centre being kept over the capsule, and a
#     stripped planar curve would delete precisely the correction. The mesh-to-hurtbox divergence it
#     implies is bounded by 0.98 m and is confined to the invulnerable window: at tick 26, where the
#     i-frames end, theta is 355.3 deg and the correction is 0.07 m.
#  3. THE BODY RIDES AT A FIXED HEIGHT WHILE IT IS OVER. Root z = ride(tuck) - ROLL_PIVOT_Z x cos(theta)
#     holds the pelvis at `ride` through the whole revolution: 0.95 m standing, ROLL_RIDE_HEIGHT while
#     tucked. Every other part of the body hangs below the pelvis by whatever the fold leaves it, so
#     ROLL_RIDE_HEIGHT is the single number that decides whether anything grazes the floor at the
#     inversion. It is the one value in this clip that a render settles and arithmetic cannot.
ROLL_REVOLUTION_DEGREES = 360.0
ROLL_PIVOT_Z = P["hip"]          # 0.98 m: the Pelvis bone's head, the point the body turns about
ROLL_RIDE_HEIGHT = 0.66          # world height of that point at full tuck (standing it is 0.95)
# Mirrors of the `player` block of Assets/Bellwrought/Data/Weapons/attacks.json. They are MIRRORS, not a
# second authority - attacks.json is the runtime truth (SHARED_CONTRACTS s4) - and they exist only so the
# revolution can be locked to the motor's curve. bw_clips.BASELINE["dodge"] supplies the TICK COUNT.
DODGE_TRAVEL_END_TICKS = 29      # player.dodgeTravelEndSeconds 0.49
DODGE_EASE = 2.0                 # player.dodgeEaseExponent
DODGE_IFRAME_TICKS = (0, 26)     # player.dodgeIFrameStart 0.00 / dodgeIFrameEnd 0.4333


def dodge_progress(tick, end=DODGE_TRAVEL_END_TICKS, e=DODGE_EASE):
    """MotionSpec.Progress(seconds, easeExponent) from Scripts/Combat/CombatTypes.cs, transcribed: the
    rational sigmoid t^e / (t^e + (1-t)^e). Keep the two in step or the wheel slips."""
    u = min(1.0, max(0.0, tick / float(end)))
    if u <= 0.0:
        return 0.0
    if u >= 1.0:
        return 1.0
    a = u ** e
    b = (1.0 - u) ** e
    return a / (a + b)


# One row per authored key: (tick, tuck 0..1, extra root dip in metres, chest fold deg, head pitch deg,
# left foot, right foot, right hand, left hand). The fold is written for a FORWARD roll and is rotated
# onto the travel axis by dodge_clip. Foot and hand positions are BODY frame (metres from the Root head,
# before the revolution); the poser wants feet in the Root's translated frame, so dodge_clip adds the
# root offset back on the way in. Hands are already Root-local and are passed through.
_ROLL_KEYS = [
    # tick tuck   dip  chest head   foot_l                foot_r                 hand_r                  hand_l
    (0,   0.00,  0.00,   5,  -3, (0.18, -0.16, 0.10), (-0.17, 0.12, 0.10), (-0.30, -0.24, 0.90), (0.30, -0.18, 0.96)),
    (3,   0.30, -0.06,  26,  -8, (0.18, -0.16, 0.10), (-0.17, 0.12, 0.10), (-0.30, -0.22, 0.72), (0.30, -0.18, 0.74)),
    (7,   0.80, -0.04,  48, -18, (0.17, -0.02, 0.26), (-0.16, 0.16, 0.30), (-0.26, -0.46, 0.42), (0.28, -0.40, 0.50)),
    (11,  1.00,  0.00,  58, -34, (0.16, -0.30, 0.78), (-0.15, -0.24, 0.82), (-0.26, -0.34, 0.92), (0.27, -0.30, 0.94)),
    (14,  1.00,  0.00,  62, -40, (0.15, -0.34, 0.92), (-0.14, -0.30, 0.96), (-0.25, -0.30, 1.00), (0.26, -0.26, 1.02)),
    (17,  1.00,  0.00,  56, -34, (0.16, -0.30, 0.80), (-0.15, -0.26, 0.84), (-0.27, -0.34, 0.88), (0.28, -0.30, 0.90)),
    (20,  0.90,  0.00,  44, -22, (0.17, -0.16, 0.42), (-0.16, -0.06, 0.36), (-0.30, -0.26, 0.72), (0.30, -0.20, 0.76)),
    (24,  0.55, -0.06,  34, -14, (0.19, -0.20, 0.12), (-0.18, 0.06, 0.10), (-0.32, -0.20, 0.80), (0.31, -0.14, 0.84)),
    (29,  0.20, -0.17,  24,  -8, (0.20, -0.22, 0.10), (-0.18, 0.10, 0.10), (-0.31, -0.16, 0.80), (0.30, -0.12, 0.86)),
    (34,  0.05, -0.08,  12,  -4, (0.19, -0.20, 0.10), (-0.18, 0.10, 0.10), (-0.30, -0.20, 0.86), (0.30, -0.16, 0.92)),
    (42,  0.00,  0.00,   5,  -3, (0.18, -0.16, 0.10), (-0.17, 0.12, 0.10), (-0.30, -0.24, 0.90), (0.30, -0.18, 0.96)),
]


def dodge_clip(pz, name, T, direction):
    """One revolution, tucked, travelling along `direction`. See the block comment above for the three
    rules. `T` is the clip length in ticks and comes from bw_clips (attacks.json dodgeDurationSeconds)."""
    st = stance_for("vigil")
    # The key schedule below is authored AGAINST the 42-tick period, so a clip length that disagrees would silently
    # drop the closing stance key and leave the body mid-rise on its last frame. Fail loudly instead: this is the one
    # cross-file dependency this lane could not land itself (see Docs/WaveJ/J1_ROLL.md "What root must run").
    if int(T) != _ROLL_KEYS[-1][0]:
        raise ValueError(
            "dodge_clip is authored for a %d-tick roll and was asked for %d. attacks.json player.dodgeDurationSeconds "
            "is 0.70; set bw_clips.BASELINE['dodge'] = 0.70 to match, or re-author _ROLL_KEYS."
            % (_ROLL_KEYS[-1][0], int(T)))
    d = Vector((direction[0], direction[1], 0.0)).normalized()
    # The spin axis is up x d, which for the four authored directions is exactly +/-X (fore/aft roll) or
    # +/-Y (lateral roll), so it decomposes into the poser's pitch/roll channels without loss:
    #   fwd  d=(0,-1) -> axis +X -> pitch +theta        back  d=(0,+1) -> axis -X -> pitch -theta
    #   left d=(+1,0) -> axis +Y -> roll  +theta        right d=(-1,0) -> axis -Y -> roll  -theta
    pitch_sign, roll_sign = -d.y, d.x
    # Keys are spaced so no single step exceeds 80 degrees. That is not a style choice: the poser
    # resolves each key's euler against the previous one with Blender's compatible_eul, which only
    # corrects a difference GREATER than 3*pi/2 (270 deg). A uniform 90-degree schedule lands exactly on
    # that threshold at the 270 -> 360 step and would silently unwind the last quarter of the
    # revolution. The largest step in _ROLL_KEYS is 72.7 degrees (tick 14 -> 17).
    schedule = []
    pz.begin(name, T, False)
    for tick, tuck, dip, chest_fold, head_pitch, fl, fr, hr, hl in _ROLL_KEYS:
        if tick > T:
            continue
        theta = ROLL_REVOLUTION_DEGREES * dodge_progress(tick)
        th = D(theta)
        # rule 2: cancel the pivot's own planar swing so the turning centre stays over the capsule
        planar = d * (-ROLL_PIVOT_Z * math.sin(th))
        # rule 3: hold the pivot at `ride` through the revolution
        ride = lerp(ROLL_PIVOT_Z + st["root"][2], ROLL_RIDE_HEIGHT, tuck)
        root = Vector((planar.x, planar.y, ride - ROLL_PIVOT_Z * math.cos(th) + dip))
        k = Key(tick, "BEZIER", "EASE_IN_OUT" if tick in (0, T) else "AUTO")
        chest = (chest_fold * pitch_sign, 0.0, chest_fold * roll_sign)
        pelvis = (chest_fold * 0.55 * pitch_sign, 0.0, chest_fold * 0.55 * roll_sign)
        head = (head_pitch * pitch_sign, 0.0, head_pitch * roll_sign)
        apply_pose(k, st, root=root, chest=chest, pelvis=pelvis, spine1=spine_from_chest(chest),
                   spine2=spine_from_chest(chest), head=head,
                   hand_r=(Vector(hr), (0.2, -0.70, -0.68), 0), hand_l=(Vector(hl), (0.2, -0.80, -0.55), 0),
                   foot_l=(Vector(fl) + root, 0, st["foot_l"][2]), foot_r=(Vector(fr) + root, 0, st["foot_r"][2]))
        # rule 1: the revolution itself, on the Root bone
        k.bone("Root", pitch=theta * pitch_sign, roll=theta * roll_sign)
        pz.key(k)
        schedule.append([tick, round(theta, 1)])
    i0, i1 = DODGE_IFRAME_TICKS
    return pz.end(policy="none", weapon=None,
                  extra={"iFrames": [i0, i1], "travelMetres": 2.58, "direction": [round(d.x, 3), round(d.y, 3)],
                         "lateCancelTick": T, "revolutionDegrees": ROLL_REVOLUTION_DEGREES,
                         "revolutionEndTick": DODGE_TRAVEL_END_TICKS,
                         "pivotHeightMetres": round(ROLL_PIVOT_Z, 3), "rideHeightMetres": ROLL_RIDE_HEIGHT,
                         "rootPlanarIsCompensationNotTravel": True,
                         "rootPlanarPeakMetres": round(ROLL_PIVOT_Z, 3), "spinSchedule": schedule})


def hurt_clip(pz, name, T, kind):
    st = stance_for("vigil")
    fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
    pz.begin(name, T, False)
    k = Key(0, "LINEAR"); apply_pose(k, st); pz.key(k)
    if kind == "front":
        hit = dict(chest=(-22, 4, 0), pelvis=(-4, 0, 0), head=(-18, 0, 0), root=(0, 0.06, st["root"][2] - 0.03))
    elif kind == "back":
        hit = dict(chest=(24, -4, 0), pelvis=(6, 0, 0), head=(16, 0, 0), root=(0, -0.06, st["root"][2] - 0.03))
    elif kind == "left":
        hit = dict(chest=(4, 0, -20), pelvis=(0, 0, -6), head=(0, 0, -14), root=(-0.06, 0, st["root"][2] - 0.03))
    elif kind == "right":
        hit = dict(chest=(4, 0, 20), pelvis=(0, 0, 6), head=(0, 0, 14), root=(0.06, 0, st["root"][2] - 0.03))
    elif kind == "heavy":
        hit = dict(chest=(-30, 10, 6), pelvis=(-6, 4, 0), head=(-22, -4, 0), root=(0, 0.14, st["root"][2] - 0.10))
    else:
        hit = dict(chest=(-40, 0, 0), pelvis=(-20, 0, 0), head=(-20, 0, 0), root=(0, 0.20, st["root"][2] - 0.12))
    peak = 3 if kind not in ("heavy", "knockdown") else 5
    k = Key(peak, "BEZIER", "EASE_OUT")
    apply_pose(k, st, root=hit["root"], chest=hit["chest"], pelvis=hit["pelvis"], head=hit["head"],
               hand_r=((-0.34, -0.06, 0.92), (0.2, -0.60, -0.77), 0), hand_l=((0.30, -0.02, 1.02), (0.3, -0.7, -0.6), 0))
    pz.key(k)
    if kind == "knockdown":
        k = Key(22, "BEZIER", "EASE_IN")
        apply_pose(k, st, root=(0, 0.55, -0.55), chest=(-60, 0, 0), pelvis=(-50, 0, 0), head=(-20, 0, 0),
                   hand_r=((-0.40, 0.30, 0.55), (0.2, -0.40, 0.90), 0), hand_l=((0.40, 0.30, 0.55), (0.2, -0.4, 0.9), 0),
                   foot_l=(fl0 + Vector((0, -0.10, 0.10)), -20, 0), foot_r=(fr0 + Vector((0, -0.10, 0.10)), -20, 0))
        pz.key(k)
        k = Key(34, "BEZIER", "EASE_OUT")
        apply_pose(k, st, root=(0, 0.80, -0.88), chest=(-80, 0, 0), pelvis=(-80, 0, 0), head=(-10, 0, 0),
                   hand_r=((-0.45, 0.55, 0.10), (0.0, -0.3, 0.95), 0), hand_l=((0.45, 0.55, 0.10), (0.0, -0.3, 0.95), 0),
                   foot_l=(fl0 + Vector((0, -0.05, 0.02)), -30, 0), foot_r=(fr0 + Vector((0, -0.05, 0.02)), -30, 0))
        pz.key(k)
        k = Key(54, "BEZIER", "EASE_IN_OUT")
        apply_pose(k, st, root=(0, 0.80, -0.88), chest=(-80, 0, 0), pelvis=(-80, 0, 0), head=(-10, 0, 0),
                   hand_r=((-0.45, 0.55, 0.10), (0.0, -0.3, 0.95), 0), hand_l=((0.45, 0.55, 0.10), (0.0, -0.3, 0.95), 0),
                   foot_l=(fl0 + Vector((0, -0.05, 0.02)), -30, 0), foot_r=(fr0 + Vector((0, -0.05, 0.02)), -30, 0))
        pz.key(k)
        k = Key(74, "BEZIER", "EASE_IN_OUT")
        apply_pose(k, st, root=(0, 0.45, -0.45), chest=(30, 0, 0), pelvis=(10, 0, 0), head=(-10, 0, 0),
                   hand_r=((-0.34, 0.10, 0.60), (0.2, -0.60, -0.77), 0), hand_l=((0.30, 0.00, 0.70), (0.3, -0.7, -0.6), 0),
                   foot_l=(fl0 + Vector((0, 0.10, 0)), 0, 0), foot_r=(fr0 + Vector((0, 0.60, 0)), 0, 0))
        pz.key(k)
        k = Key(T, "BEZIER", "EASE_IN_OUT")
        apply_pose(k, st, root=(0, 0.40, st["root"][2]), foot_l=(fl0 + Vector((0, 0.40, 0)), 0, st["foot_l"][2]), foot_r=(fr0 + Vector((0, 0.40, 0)), 0, st["foot_r"][2]))
        pz.key(k)
        return pz.end(policy="xz", weapon=None, extra={"riseTick": 54})
    hold = peak + (3 if kind != "heavy" else 12)
    k = Key(hold, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, root=hit["root"], chest=hit["chest"], pelvis=hit["pelvis"], head=hit["head"],
               hand_r=((-0.34, -0.06, 0.92), (0.2, -0.60, -0.77), 0), hand_l=((0.30, -0.02, 1.02), (0.3, -0.7, -0.6), 0))
    pz.key(k)
    k = Key(T, "BEZIER", "EASE_IN_OUT"); apply_pose(k, st); pz.key(k)
    return pz.end(policy="none", weapon=None, extra={"hitDirection": kind})


# ---- the Mourning Phial (J1, Wave J) -------------------------------------------------------------
# Joel, after Wave H: "the drinking is a little slow." Two things were slow and only one of them was a
# number. The NUMBER is attacks.json player.phialApplySeconds, 0.78 s -> 0.40 s; the derivation is in
# that row's notes and in Docs/WaveJ/J1_ROLL.md s3. The CLIP is the other half: its beats were pinned
# at ev-14 / ev / ev+8 = ticks 33 / 47 / 55 of a 69-tick clip, so the last 14 ticks (0.233 s, a fifth of
# a commitment the player cannot attack out of) were a HELD STANCE - no motion at all - and the first 33
# were one slow reach. A 0.55 s reach is a longer wind-up than every attack in the kit except the Maul's
# heavy (0.68 s): the player spent longer reaching for a bottle than winding up a two-handed maul.
# The beats below are fractions of the clip instead, so the drink lands early and the recovery runs all
# the way to the last frame.
HEAL_APPLY_TICK = 24             # mirrors attacks.json player.phialApplySeconds 0.40 (0.40 x 60 = 24)
HEAL_RAISE_TICKS = 14            # the flask's own travel to the lips, unchanged from the first pass


def heal_clip(pz, name, T):
    st = stance_for("vigil")
    ev = min(HEAL_APPLY_TICK, T - 6)
    pz.begin(name, T, False)
    k = Key(0, "BEZIER", "EASE_IN"); apply_pose(k, st); pz.key(k)
    # reach: the flask comes off the hip. ev - HEAL_RAISE_TICKS, so the raise keeps its authored length
    # and everything taken out of the phial's latency comes out of the reach, which is where it was.
    k = Key(max(2, ev - HEAL_RAISE_TICKS), "QUAD", "EASE_OUT")
    apply_pose(k, st, hand_l=((0.22, -0.26, 1.02), (0.3, -0.7, 0.62), 0), chest=(4, 8, 0), head=(-4, -6, 0))
    pz.key(k)
    # the drink: head back, flask at the lips. THIS TICK IS THE APPLICATION EVENT.
    k = Key(ev, "QUAD", "EASE_OUT")
    apply_pose(k, st, hand_l=((0.04, -0.20, 1.60), (0.1, -0.4, 0.91), 0), chest=(-4, 6, 0), head=(-18, -4, 0))
    pz.key(k)
    # and the recovery, in three beats that reach the last frame instead of stopping two thirds in
    k = Key(ev + max(4, (T - ev) // 5), "SINE", "EASE_IN_OUT")
    apply_pose(k, st, hand_l=((0.08, -0.26, 1.50), (0.1, -0.5, 0.84), 0), chest=(-2, 6, 0), head=(-14, -4, 0))
    pz.key(k)
    k = Key(ev + max(8, ((T - ev) * 3) // 5), "SINE", "EASE_IN_OUT")
    apply_pose(k, st, hand_l=((0.24, -0.24, 1.10), (0.3, -0.7, 0.56), 0), chest=(2, 7, 0), head=(-6, -6, 0))
    pz.key(k)
    k = Key(T, "BEZIER", "EASE_IN_OUT"); apply_pose(k, st); pz.key(k)
    return pz.end(weapon=None, extra={"applicationTick": ev, "raiseTicks": HEAL_RAISE_TICKS,
                                      "moveSpeedFraction": 0.35})


def death_clip(pz, name, T):
    st = stance_for("vigil")
    fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
    pz.begin(name, T, False)
    k = Key(0, "BEZIER", "EASE_IN"); apply_pose(k, st); pz.key(k)
    k = Key(10, "BEZIER", "EASE_OUT")
    apply_pose(k, st, root=(0, 0.04, st["root"][2] - 0.04), chest=(-14, 4, 0), head=(-12, 0, 0),
               hand_r=((-0.36, -0.04, 0.84), (0.1, -0.5, -0.86), 0), hand_l=((0.24, -0.16, 1.10), (0.3, -0.8, -0.5), 0))
    pz.key(k)
    k = Key(40, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, root=(0, 0.10, -0.44), chest=(38, 6, 4), pelvis=(10, 0, 0), head=(20, 0, 0),
               hand_r=((-0.38, -0.18, 0.44), (0.1, -0.7, -0.70), 0), hand_l=((0.30, -0.30, 0.70), (0.2, -0.9, -0.4), 0),
               foot_l=(fl0 + Vector((0, -0.16, 0)), 0, 8), foot_r=(fr0 + Vector((0, 0.36, 0.0)), 60, -20))
    pz.key(k)
    k = Key(90, "BEZIER", "EASE_IN")
    apply_pose(k, st, root=(0, -0.20, -0.86), chest=(84, 8, 6), pelvis=(70, 0, 0), head=(10, 0, 0),
               hand_r=((-0.44, -0.55, 0.10), (0.1, -0.9, -0.40), 0), hand_l=((0.42, -0.50, 0.12), (0.2, -0.9, -0.4), 0),
               foot_l=(fl0 + Vector((0, 0.20, 0.0)), 70, 8), foot_r=(fr0 + Vector((0, 0.36, 0.0)), 70, -20))
    pz.key(k)
    k = Key(T, "BEZIER")
    apply_pose(k, st, root=(0, -0.20, -0.88), chest=(86, 8, 6), pelvis=(72, 0, 0), head=(12, 0, 0),
               hand_r=((-0.44, -0.55, 0.10), (0.1, -0.9, -0.40), 0), hand_l=((0.42, -0.50, 0.12), (0.2, -0.9, -0.4), 0),
               foot_l=(fl0 + Vector((0, 0.20, 0.0)), 70, 8), foot_r=(fr0 + Vector((0, 0.36, 0.0)), 70, -20))
    pz.key(k)
    return pz.end(policy="xz", weapon=None, extra={"bossFreezeTick": bw_clips.ticks(0.40), "deathScreenTick": bw_clips.ticks(1.20)})


def victory_clip(pz, name, T):
    st = stance_for("vigil")
    pz.begin(name, T, False)
    k = Key(0, "BEZIER", "EASE_IN"); apply_pose(k, st); pz.key(k)
    k = Key(50, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, hand_r=((-0.20, -0.20, 1.40), (0.05, -0.30, 0.95), 0), chest=(-4, 0, 0), head=(-12, 0, 0))
    pz.key(k)
    k = Key(95, "BEZIER", "EASE_OUT")
    apply_pose(k, st, hand_r=((-0.16, -0.10, 1.66), (0.02, 0.05, 1.0), 0), chest=(-10, 0, 0), head=(-20, 0, 0), root=(0, 0, st["root"][2] + 0.02))
    pz.key(k)
    k = Key(T, "BEZIER")
    apply_pose(k, st, hand_r=((-0.16, -0.10, 1.64), (0.02, 0.05, 1.0), 0), chest=(-9, 0, 0), head=(-18, 0, 0), root=(0, 0, st["root"][2] + 0.02))
    pz.key(k)
    return pz.end(weapon=None)


def grabbed_clip(pz, name, T):
    """Held off the ground by a boss grab: lifted, limbs slack, a slow struggle; holds at the end."""
    st = stance_for("vigil")
    fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
    pz.begin(name, T, False)
    k = Key(0, "BEZIER", "EASE_IN"); apply_pose(k, st); pz.key(k)
    for t, amp in ((8, 1.0), (T // 2, 0.6), (T, 1.0)):
        k = Key(t, "BEZIER", "EASE_IN_OUT")
        apply_pose(k, st, root=(0.0, 0.02, st["root"][2] + 0.22 * amp), chest=(-14 * amp, 6 * amp, 8 * amp), pelvis=(-8 * amp, 0, 0), head=(-10 * amp, -8 * amp, 0),
                   hand_r=((-0.42, -0.02, 0.82 + 0.06 * amp), (0.2, -0.3, -0.93), 0), hand_l=((0.40, 0.02, 0.86 - 0.04 * amp), (0.2, -0.3, -0.93), 0),
                   foot_l=(Vector((fl0.x, fl0.y + 0.06, P["ankle"] + 0.22 * amp)), -30, st["foot_l"][2]),
                   foot_r=(Vector((fr0.x, fr0.y + 0.02, P["ankle"] + 0.20 * amp)), -35, st["foot_r"][2]))
        pz.key(k)
    return pz.end(weapon=None, extra={"holdsLastFrame": True})


def interact_clip(pz, name, T):
    """Short reach with the free (left) hand: lean in, touch at T/2, settle."""
    st = stance_for("vigil")
    pz.begin(name, T, False)
    k = Key(0, "BEZIER", "EASE_IN"); apply_pose(k, st); pz.key(k)
    k = Key(T // 2, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, root=(0, -0.04, st["root"][2] - 0.02), hand_l=((0.22, -0.52, 1.02), (0.1, -0.95, -0.30), 0), chest=(12, 6, 0), head=(6, -4, 0))
    pz.key(k)
    k = Key(T // 2 + 6, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, root=(0, -0.04, st["root"][2] - 0.02), hand_l=((0.22, -0.50, 1.00), (0.1, -0.95, -0.30), 0), chest=(11, 6, 0), head=(5, -4, 0))
    pz.key(k)
    k = Key(T, "BEZIER"); apply_pose(k, st); pz.key(k)
    return pz.end(weapon=None, extra={"touchTick": T // 2})


def glaive_art_recover_clip(pz, name, T):
    """After Reaping Passage part 3: from the retreating-hook follow-through back to the Glaive stance."""
    st = stance_for("glaive")
    # the same weapon-expressed follow-through beat part 3 actually ends on (F-3)
    fol = weapon_beat("glaive", arch_hook_retreat()["fol"], "fol")
    fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
    pz.begin(name, T, False)
    k = Key(0, "LINEAR")
    apply_pose(k, st, chest=fol["chest"], pelvis=fol["pelvis"], head=fol["head"], hand_r=fol["hand_r"], grip="Glaive",
               foot_l=(fl0 + Vector((0, 0.35, 0)), 0, st["foot_l"][2]), foot_r=(fr0 + Vector((0, 0.35, 0)), 0, st["foot_r"][2]))
    pz.key(k)
    k = Key(T // 2, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, chest=(-4, -4, 0), pelvis=(-2, -2, 0), head=(-2, 2, 0), hand_r=((-0.26, -0.02, 1.02), (0.12, -0.70, 0.70), 0), grip="Glaive",
               foot_l=(fl0 + Vector((0, 0.35, 0)), 0, st["foot_l"][2]), foot_r=(fr0 + Vector((0, 0.10, 0.06)), 12, st["foot_r"][2]))
    pz.key(k)
    k = Key(T, "BEZIER", "EASE_IN_OUT")
    apply_pose(k, st, foot_l=(fl0 + Vector((0, 0.35, 0)), 0, st["foot_l"][2]), foot_r=(fr0 + Vector((0, 0.35, 0)), 0, st["foot_r"][2]))
    pz.key(k)
    return pz.end(weapon="glaive")


def art_leap_clip(pz, row, name=None):
    st = stance_for("maul")
    T = row["ticks"]
    name = name or bw_clips.clip_name(row["clip"], "maul")
    fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
    ov = {p: weapon_beat("maul", b, p) for p, b in arch_overhead(deep=True).items() if p != "two_hand"}
    ant, midb, land = ov["ant"], ov["mid"], ov["c1"]
    pz.begin(name, T, False)
    k = Key(0, "SINE", "EASE_IN"); apply_pose(k, st); pz.key(k)
    k = Key(8, "QUAD", "EASE_IN")
    apply_pose(k, st, root=(0, 0.0, st["root"][2] - 0.16), chest=(18, 0, 0), pelvis=(8, 0, 0), head=(4, 0, 0), hand_r=((-0.24, 0.06, 0.96), (0.4, 0.3, 0.86), 0))
    pz.key(k)
    for t, u in ((16, 0.30), (22, 0.55), (30, 0.80)):
        y = -4.0 * u
        z = 0.70 * math.sin(math.pi * u)
        k = Key(t, "SINE", "EASE_IN_OUT")
        apply_pose(k, st, root=(0, y, st["root"][2] + z), chest=(ant["chest"][0] - 6, 0, 0), pelvis=(-4, 0, 0), head=(ant["head"][0], 0, 0),
                   hand_r=ant["hand_r"], foot_l=(Vector((fl0.x, y - 0.05, P["ankle"] + z + 0.10)), 25, 8), foot_r=(Vector((fr0.x, y + 0.20, P["ankle"] + z + 0.18)), 30, -10))
        pz.key(k)
    # The chop belongs to the FALL, not to the impact clip. art_land's contact window opens on its
    # very first tick, so the maul has to arrive already buried - and it used to get there by
    # teleporting: leap ended with the hammer overhead and land opened at the contact-end pose, a
    # measured 177.6 deg (Hand_L) flip across one cross-fade. The descent is now authored here: the
    # hammer commits on the way down and the leap ENDS at touchdown, on exactly the pose art_land
    # opens on.
    yq = -4.0 * 0.93
    k = Key(T - 5, "QUAD", "EASE_IN")
    apply_pose(k, st, root=(0, yq, st["root"][2] + 0.70 * math.sin(math.pi * 0.93) * 0.45), chest=(midb["chest"][0] - 10, 0, 0),
               pelvis=(midb["pelvis"][0] - 8, 0, 0), head=(midb["head"][0], 0, 0), hand_r=midb["hand_r"],
               foot_l=(Vector((fl0.x, yq - 0.08, P["ankle"] + 0.24)), 18, 8), foot_r=(Vector((fr0.x, yq + 0.18, P["ankle"] + 0.28)), 20, -10))
    pz.key(k)
    k = Key(T, "LINEAR")
    apply_pose(k, st, root=(0, -4.0, st["root"][2] - 0.02), chest=land["chest"], pelvis=land["pelvis"], head=land["head"],
               hand_r=land["hand_r"], foot_l=(Vector((fl0.x, -4.0 - 0.10, P["ankle"])), 0, 8), foot_r=(Vector((fr0.x, -4.0 + 0.16, P["ankle"])), 0, -10))
    pz.key(k)
    return pz.end(policy="xz", weapon="maul", attack=row, extra={"arcMetres": 4.0, "riseMetres": 0.70})


def art_land_clip(pz, row, name=None):
    st = stance_for("maul")
    T = row["ticks"]
    name = name or bw_clips.clip_name(row["clip"], "maul")
    c0, c1 = row["contactWindow"]
    fl0, fr0 = Vector(st["foot_l"][0]), Vector(st["foot_r"][0])
    # frame 0 IS the pose art_leap now ends on: the maul-bodied contact-end beat (F-3), so the
    # hand-off carries no flip and the impact tick shows a hammer that is already there.
    land = weapon_beat("maul", arch_overhead(deep=True)["c1"], "c1")
    deep_hand = ((-0.06, -0.40, 0.55), (0.05, -0.36, -0.93), 0)
    pz.begin(name, T, False)
    k = Key(0, "CUBIC", "EASE_OUT")
    apply_pose(k, st, root=(0, 0, st["root"][2] - 0.02), chest=land["chest"], pelvis=land["pelvis"], head=land["head"],
               hand_r=land["hand_r"], foot_l=(fl0 + Vector((0, -0.10, 0)), 0, 8), foot_r=(fr0 + Vector((0, 0.16, 0)), 0, -10))
    pz.key(k)
    k = Key(c1 + 1, "CUBIC", "EASE_OUT")
    apply_pose(k, st, root=(0, 0, st["root"][2] - 0.22), chest=(land["chest"][0] + 8, 2, 0), pelvis=(land["pelvis"][0] + 7, 0, 0), head=(land["head"][0] + 2, 0, 0),
               hand_r=deep_hand, foot_l=(fl0 + Vector((0, -0.10, 0)), 0, 8), foot_r=(fr0 + Vector((0, 0.16, 0)), 0, -10))
    pz.key(k)
    k = Key(40, "SINE", "EASE_IN_OUT")
    apply_pose(k, st, root=(0, 0, st["root"][2] - 0.16), chest=(land["chest"][0], 2, 0), pelvis=(land["pelvis"][0], 0, 0), head=(8, 0, 0),
               hand_r=deep_hand, foot_l=(fl0 + Vector((0, -0.10, 0)), 0, 8), foot_r=(fr0 + Vector((0, 0.16, 0)), 0, -10))
    pz.key(k)
    k = Key(T, "SINE", "EASE_IN_OUT")
    apply_pose(k, st, foot_l=(fl0 + Vector((0, -0.10, 0)), 0, 8), foot_r=(fr0 + Vector((0, 0.16, 0)), 0, -10))
    pz.key(k)
    return pz.end(contact=(c0, c1), policy="none", weapon="maul", attack=row, extra={"outerRadius": 2.2})


def art_stance_loop(pz, row, name=None):
    """The braced Answering-Cut stance. Its amp = 0 beat is `art_stance_pose()`, which both Vigil Art
    cuts also open on, so the stance -> cut cross-fade has nothing to absorb."""
    st = stance_for("vigil")
    base = art_stance_pose()
    rt, hr = Vector(base["root"]), base["hand_r"]
    T = row["ticks"]
    name = name or bw_clips.clip_name(row["clip"], "vigil", True)
    pz.begin(name, T, True)
    for t, amp in ((0, 0.0), (T // 2, 1.0), (T, 0.0)):
        k = Key(t, "SINE", "EASE_IN_OUT")
        apply_pose(k, st, **dict(base, root=(rt[0], rt[1], rt[2] - 0.005 * amp),
                                 hand_r=(Vector(hr[0]) + Vector((0, 0, 0.01 * amp)), hr[1], hr[2])))
        pz.key(k)
    return pz.end(weapon="vigil", attack=row, extra={"deflectReady": True})


# ---- driver ------------------------------------------------------------------------------------

DIRS = {"n": (0, -1), "ne": (-0.7071, -0.7071), "e": (-1, 0), "se": (-0.7071, 0.7071), "s": (0, 1), "sw": (0.7071, 0.7071),
        "w": (1, 0), "nw": (0.7071, -0.7071)}


GUARD_CLIPS = ("guard_enter", "guard_loop", "guard_impact", "deflect", "guard_exit", "guard_break")


def _shared_builder(pz, clip, T, loop):
    """callable(name) authoring the shared clip `clip` under `name`."""
    if clip == "idle_loop":
        return lambda name: idle_loop(pz, "vigil", name, T, meta_weapon=None)
    if clip.startswith("walk_"):
        token = clip.split("_")[1]
        d = DIRS[token]
        stride = WALK_STRIDE["n"] if abs(d[1]) > 0.9 else (WALK_STRIDE["diag"] if abs(d[1]) > 0.5 else WALK_STRIDE["side"])
        return lambda name: locomotion(pz, name, T, d, stride, weapon="vigil")
    if clip == "run_loop":
        return lambda name: locomotion(pz, name, T, (0, -1), RUN_STRIDE, bob=0.045, lean=14.0, weapon="vigil", run=True)
    if clip in ("turn_l", "turn_r"):
        return lambda name: turn_clip(pz, name, T, 1 if clip == "turn_l" else -1)
    if clip.startswith("dodge_"):
        d = {"fwd": (0, -1), "back": (0, 1), "left": (1, 0), "right": (-1, 0)}[clip.split("_")[1]]
        return lambda name: dodge_clip(pz, name, T, d)
    if clip.startswith("hurt_"):
        return lambda name: hurt_clip(pz, name, T, clip.split("_")[1])
    if clip == "heal":
        return lambda name: heal_clip(pz, name, T)
    if clip == "death":
        return lambda name: death_clip(pz, name, T)
    if clip == "victory":
        return lambda name: victory_clip(pz, name, T)
    if clip == "grabbed":
        return lambda name: grabbed_clip(pz, name, T)
    if clip == "interact":
        return lambda name: interact_clip(pz, name, T)
    raise ValueError("no builder for shared clip %r" % clip)


def _weapon_builder(pz, w, clip, T, loop):
    if clip == "idle_loop":
        return lambda name: idle_loop(pz, w, name, T)
    if clip == "equip":
        return lambda name: equip_clip(pz, w, name, T)
    if clip == "charged_hold_loop":
        return lambda name: charged_hold(pz, w, name, T)
    if clip in GUARD_CLIPS:
        return lambda name: guard_clip(pz, w, clip, name, T)
    if clip == "art_recover":
        return lambda name: glaive_art_recover_clip(pz, name, T)
    raise ValueError("no builder for weapon clip %r" % clip)


def _attack_builder(pz, row, log):
    aid = row["attackId"]
    if aid == "maul.art.leap":
        return lambda name: art_leap_clip(pz, row, name)
    if aid == "maul.art.land":
        return lambda name: art_land_clip(pz, row, name)
    if aid == "vigil.art.stance":
        return lambda name: art_stance_loop(pz, row, name)
    return lambda name: attack_clip(pz, row, log, name)


def author_all(arm, log, wanted=None):
    """Author every clip of bw_clips.inventory() (canonical clips, then B2 alias clips) in inventory
    order. Returns the per-clip result dicts."""
    pz = Poser(arm, bw_clips.SUBJECT)
    pz.next_alias_of = None
    results = []

    def want(name):
        return wanted is None or name in wanted or name[len(bw_clips.SUBJECT) + 1:] in wanted

    builders = {}
    for clip, T, loop, _n in bw_clips.SHARED_CLIPS:
        builders[bw_clips.clip_name(clip, None, loop)] = _shared_builder(pz, clip, T, loop)
    for w in bw_clips.WEAPONS:
        for clip, T, loop, _n in bw_clips.weapon_clip_rows(w):
            builders[bw_clips.clip_name(clip, w, loop)] = _weapon_builder(pz, w, clip, T, loop)
        for row in bw_clips.attack_rows(w):
            builders[bw_clips.clip_name(row["clip"], w, row["clip"].endswith("_loop"))] = _attack_builder(pz, row, log)

    for name, _T, _loop, _w, _row in bw_clips.inventory():
        if not want(name):
            continue
        canon = bw_clips.ALIASES.get(name)
        pz.next_alias_of = canon
        r = builders[canon or name](name)
        results.append(r)
        log.info("clip %-40s ticks=%3d loop=%s fcurves=%3d keys=%s contact=%s plants=%d policy=%s%s" % (
            r["name"], r["ticks"], r["loop"], r["fcurves"], r["keys"], r["contact"], r["plants"], r["policy"],
            (" alias->" + canon) if canon else ""))
    return results
