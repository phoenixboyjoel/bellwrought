"""morrowfang_anim - every Morrowfang clip as a Blender 5.2 slotted Action (C3).

Authoring model (mirrors Tools/blender/player/unfinished_anim so the two read the same way):
the four limbs are driven by IK targets parented to Root, so a pose is written in metres in the
hound's own frame (facing -Y, left +X, up +Z), and the spine, neck, head, jaw, ears, tail and collar
are written as world-space rotation deltas in degrees:

    root(x, y, z)                Root offset (planar part stripped at export per rootMotionPolicy)
    yaw(deg)                     Root rotation about +Z; +yaw turns the hound to its own LEFT
    spine(pelvis=..., chest=..., neck1=..., head=..., jaw=..., tail1=..., collar=..., ear_l=...)
                                 each (pitch, yaw, roll) in degrees; +pitch = nose/tip DOWN
    paw(side, kind, pos, pitch)  kind "fore"|"hind"; pos is the world paw position, so a planted paw
                                 stays put while Root travels under it

Timing is never invented. Every attack's beats come from morrowfang_clips, which transcribes
Docs/ATTACK_CATALOG.md at 60 Hz, and each attack is laid out as:

    frame 0            the ENTRY pose (D-021), which is the idle stance unless the clip declares an
                       entry archetype
    tell               the anticipation silhouette, reached ~3 ticks before the tell ends and then
                       HELD, so the wind-up is a readable pose and not a blur (spec s11.8)
    contact start/end  a LINEAR snap into contact, a held contact frame, then the sweep
    overshoot          the follow-through past contact
    recovery           an eased return that only reaches neutral ON THE LAST FRAME - spec s15.6:
                       "a punish window should not end before the boss animation visually recovers"

The chain is baked secondary motion, not a simulation: the collar anchor's world velocity drives a
target deflection, a spring-damper follower gives it lag/overshoot/settle, and each link down the
chain lags the one above it (D-016 rejects runtime cloth chains). Downward deflection is clamped so
the links that lie on the floor stay on it.
"""

import math

import bpy
from mathutils import Matrix, Vector

from bw_pipeline import bw_actions
import morrowfang_clips as MC
from morrowfang_rig import FORE_PAW_REST, HIND_PAW_REST, P, chain_names

D = math.radians
SPINE_KEYS = {
    "pelvis": "Pelvis", "spine1": "Spine_01", "spine2": "Spine_02", "chest": "Chest",
    "neck1": "Neck_01", "neck2": "Neck_02", "head": "Head", "jaw": "Jaw",
    "ear_l": "Ear_L", "ear_r": "Ear_R",
    "tail1": "Tail_01", "tail2": "Tail_02", "tail3": "Tail_03", "collar": "Collar",
}
CHAIN = chain_names()
PAW_REST = {"fore": FORE_PAW_REST, "hind": HIND_PAW_REST}
PAW_BONE = {"fore": "IK_Fore_%s", "hind": "IK_Hind_%s"}
FLOOR_Z = 0.05


def lerp(a, b, t):
    return a + (b - a) * t


def vlerp(a, b, t):
    return Vector(a).lerp(Vector(b), t)


def ease(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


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

    def yaw(self, deg):
        self.channels.append(("yaw", float(deg)))
        return self

    def spine(self, **kw):
        for k, v in kw.items():
            self.channels.append(("bone", (SPINE_KEYS[k], tuple(v))))
        return self

    def bone(self, name, pitch=0.0, yaw=0.0, roll=0.0):
        self.channels.append(("bone", (name, (pitch, yaw, roll))))
        return self

    def paw(self, side, kind, pos, pitch=0.0, yaw=0.0):
        self.channels.append(("paw", (side, kind, Vector(pos), float(pitch), float(yaw))))
        return self


class Poser:
    def __init__(self, arm, subject=MC.SUBJECT):
        self.arm = arm
        self.subject = subject
        self.rest_rot = {b.name: b.matrix_local.to_3x3() for b in arm.data.bones}
        self.rest_head = {b.name: Vector(b.head_local) for b in arm.data.bones}
        self.act = None

    # -- clip lifecycle ----------------------------------------------------------------------
    def begin(self, name, ticks, loop):
        bw_actions.reset_pose(self.arm)
        self.act, self.slot = bw_actions.create_action(self.arm, name, 0, int(ticks), MC.is_loop_name(name))
        self.ticks = int(ticks)
        self.loop = bool(loop)
        self.prev_euler = {}
        self.styles = {}
        self.last_root = Vector((0, 0, 0))
        return self.act

    def key(self, key):
        f = key.frame
        bpy.context.scene.frame_set(f)
        root_off = key.root_offset if key.root_offset is not None else self.last_root
        for kind, data in key.channels:
            if kind == "root":
                self._key_root(f, Vector(data))
                self.last_root = Vector(data)
            elif kind == "yaw":
                self._key_root_yaw(f, data)
            elif kind == "bone":
                name, (pitch, yw, roll) = data
                self._key_world_rot(name, f, self._rot_pyr(pitch, yw, roll))
            elif kind == "paw":
                side, pk, pos, pitch, yw = data
                rot = Matrix.Rotation(D(yw), 3, "Z") @ Matrix.Rotation(D(pitch), 3, "X")
                # BODY-RELATIVE, deliberately: `pos` is where the paw sits relative to the hound, so a
                # clip that travels 6.5 m carries its legs with it. The first pass subtracted the Root
                # offset (the player's world-absolute convention, right for a 0.3 m lunge and wrong for
                # a pounce), which left the paws at the origin, the IK fully stretched, and
                # chain_pounce_miss opening 182 deg from the landing it is entered from.
                self._key_target(PAW_BONE[pk] % side, f, pos, rot, root_off=None)
        self.styles[f] = (key.interp, key.easing)

    def end(self, contact=None, contacts=None, policy="none", attack=None, extra=None, chain=True,
            chain_velocity=None, kind="clip", entry="idle", entry_pose=None):
        act = self.act
        self._apply_styles()
        if chain:
            self._bake_chain(chain_velocity)
        curve = bw_actions.sample_bone_world_positions(self.arm, act, "Root") if policy != "none" else []
        plants = self._foot_plants()
        windows = contacts or ([list(contact)] if contact else [])
        hit = []
        for i, (a, b) in enumerate(windows):
            hit.append({"frame": int(a), "event": "hitbox_on", "instance": i,
                        "sockets": (extra or {}).get("hitChains", [])})
            hit.append({"frame": int(b), "event": "hitbox_off", "instance": i})
        vfx, sfx = [], []
        for (a, b) in windows:
            vfx.append({"frame": int(a), "socket": "VFX_Collar", "event": "impact_flare"})
            sfx.append({"frame": max(0, int(a) - 3), "event": "whoosh"})
        ext = {"kind": kind, "entryArchetype": entry, "entryPose": entry_pose,
               "attackId": attack["attackId"] if attack else None}
        interrupts = []
        if windows and not self.loop:
            last = int(windows[-1][1])
            interrupts.append({"frames": [last + 1, self.ticks], "kind": "recovery"})
            ext["punishWindow"] = [last + 1, self.ticks]
        if extra:
            ext.update(extra)
        meta = bw_actions.make_clip_meta(act.name, 0, self.ticks, root_motion_policy=policy,
                                         movement_curve=curve, foot_plants=plants,
                                         contact_window=(windows[0] if windows else None),
                                         hitbox_events=hit, vfx_events=vfx, sound_events=sfx,
                                         interrupt_windows=interrupts, extra=ext)
        bw_actions.store_clip_meta(act, meta)
        bw_actions.reset_pose(self.arm)
        return {"name": act.name, "ticks": self.ticks, "loop": self.loop, "kind": kind, "entry": entry,
                "fcurves": bw_actions.fcurve_count(act), "keys": bw_actions.key_frame_range(act),
                "contacts": windows, "plants": len(plants), "policy": policy}

    # -- channel implementations --------------------------------------------------------------
    def _rot_pyr(self, pitch, yw, roll):
        return Matrix.Rotation(D(yw), 3, "Z") @ Matrix.Rotation(D(pitch), 3, "X") @ Matrix.Rotation(D(roll), 3, "Y")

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

    def _key_root_yaw(self, frame, deg):
        self._key_world_rot("Root", frame, Matrix.Rotation(D(deg), 3, "Z"))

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

    def _apply_styles(self):
        for fc in bw_actions.iter_fcurves(self.act, self.slot):
            for kp in fc.keyframe_points:
                f = int(round(kp.co[0]))
                interp, easing = self.styles.get(f, ("BEZIER", "AUTO"))
                kp.interpolation = interp
                kp.easing = easing
            fc.update()

    # -- baked secondary motion (the chain) ----------------------------------------------------
    def _anchor_positions(self):
        """World path of the chain's anchor (the head of Chain_01) with the chain still at rest, so
        the driving signal carries the collar's swing and the gait bob, not just the body's travel."""
        scene = bpy.context.scene
        pb = self.arm.pose.bones[CHAIN[0]]
        out = []
        for f in range(0, self.ticks + 1):
            scene.frame_set(f)
            out.append((self.arm.matrix_world @ pb.matrix).translation.copy())
        return out

    @staticmethod
    def _follow(target, loop, stiff=0.20, drag=0.36, passes=4):
        """Spring-damper follower over a frame sequence: the chain chases `target` with lag,
        overshoots and settles. Loops are integrated over the true period (n-1 frames) for several
        passes so the result is periodic without a seam fix-up (the player's mantle rule)."""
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

    def _bake_chain(self, virtual_velocity=None, k=520.0, lag=2, damp=0.80,
                    max_up=52.0, max_down=9.0, max_side=56.0):
        """`virtual_velocity` is a Vector or a callable(frame) -> Vector added to the measured anchor
        velocity. It is how an authored chain state is expressed - the Chain Pounce tell pulls the
        chain taut along the launch line by feeding a strong backward velocity through the wind-up
        rather than by hand-keying six links.

        Downward deflection is clamped hard (max_down) because the far links rest ON the floor and a
        free follower would drive them through it."""
        pos = self._anchor_positions()
        n = self.ticks + 1
        vel = []
        for f in range(n):
            if self.loop:
                v = pos[f] - pos[(f - 1) % max(1, n - 1)] if n > 1 else Vector((0, 0, 0))
            else:
                v = pos[f] - pos[f - 1] if f > 0 else Vector((0, 0, 0))
            if virtual_velocity is not None:
                v = v + Vector(virtual_velocity(f) if callable(virtual_velocity) else virtual_velocity)
            vel.append(v)
        tx, tz = [], []
        for f in range(n):
            # +X rotation pitches a link DOWN, so forward travel (-Y velocity) has to lift the chain
            up = k * vel[f].y - 900.0 * vel[f].z
            tx.append(max(-max_up, min(max_down, -up)))
            tz.append(max(-max_side, min(max_side, -k * vel[f].x)))
        ax = self._follow(tx, self.loop)
        az = self._follow(tz, self.loop)
        frames = sorted(set(list(range(0, self.ticks + 1, 2)) + [self.ticks]))
        for i, bone in enumerate(CHAIN):
            for f in frames:
                src = f - lag * i
                src = src % max(1, n - 1) if self.loop else max(0, src)
                dx = ax[src] * (damp ** i)
                dz = az[src] * (damp ** i)
                if i > 0:
                    sp = f - lag * (i - 1)
                    sp = sp % max(1, n - 1) if self.loop else max(0, sp)
                    dx -= ax[sp] * (damp ** (i - 1))
                    dz -= az[sp] * (damp ** (i - 1))
                bpy.context.scene.frame_set(f)
                self._key_world_rot(bone, f, Matrix.Rotation(D(dx), 3, "X") @ Matrix.Rotation(D(dz), 3, "Z"))
        for fc in bw_actions.iter_fcurves(self.act, self.slot):
            if 'pose.bones["Chain_' in fc.data_path:
                for kp in fc.keyframe_points:
                    kp.interpolation = "BEZIER"
                    kp.easing = "AUTO"
                fc.update()

    def _foot_plants(self, eps=0.03):
        scene = bpy.context.scene
        plants = []
        for kind in ("fore", "hind"):
            for side in ("L", "R"):
                pb = self.arm.pose.bones[PAW_BONE[kind] % side]
                rest_z = PAW_REST[kind][side].z
                down = []
                for f in range(0, self.ticks + 1):
                    scene.frame_set(f)
                    down.append((self.arm.matrix_world @ pb.matrix).translation.z < rest_z + eps)
                start = None
                for f, d in enumerate(down):
                    if d and start is None:
                        start = f
                    elif not d and start is not None:
                        plants.append({"limb": "%s_%s" % (kind, side.lower()), "start": start, "end": f - 1})
                        start = None
                if start is not None:
                    plants.append({"limb": "%s_%s" % (kind, side.lower()), "start": start, "end": self.ticks})
        return plants


# ---- the pose vocabulary -------------------------------------------------------------------------
# A pose is a plain dict of channel keywords. `apply_pose` writes one onto a Key; `merge` overrides
# named channels. Every ENTRY ARCHETYPE below is one of these dicts, defined exactly ONCE and read by
# both the clip that holds the pose and the clip that opens on it (D-021).

def stance():
    """The idle stance: the resting pose of the whole encounter, and the default entry for every clip
    that does not declare otherwise. Head carried low and forward, weight slightly back."""
    return dict(
        root=(0.0, 0.0, -0.02), yaw=0.0,
        pelvis=(2, 0, 0), spine1=(1, 0, 0), spine2=(0, 0, 0), chest=(-2, 0, 0),
        neck1=(7, 0, 0), neck2=(5, 0, 0), head=(-5, 0, 0), jaw=(0, 0, 0),
        ear_l=(0, 0, 0), ear_r=(0, 0, 0),
        tail1=(8, 0, 0), tail2=(10, 0, 0), tail3=(8, 0, 0), collar=(0, 0, 0),
        fore_l=(FORE_PAW_REST["L"], 0, 0), fore_r=(FORE_PAW_REST["R"], 0, 0),
        hind_l=(HIND_PAW_REST["L"], 0, 0), hind_r=(HIND_PAW_REST["R"], 0, 0),
    )


def merge(base, **over):
    out = dict(base)
    out.update(over)
    return out


def paw_at(kind, side, fwd=0.0, out=0.0, lift=0.0):
    """A paw position relative to its rest place: `fwd` metres toward -Y, `out` metres laterally away
    from the body, `lift` metres up."""
    p = Vector(PAW_REST[kind][side])
    sx = 1.0 if side == "L" else -1.0
    return p + Vector((out * sx, -fwd, lift))


def apply_pose(k, pose):
    k.root(*pose["root"])
    k.yaw(pose.get("yaw", 0.0))
    k.spine(**{n: pose[n] for n in SPINE_KEYS if n in pose})
    for kind in ("fore", "hind"):
        for side in ("L", "R"):
            key = "%s_%s" % (kind, side.lower())
            if key in pose:
                pos, pitch, yw = pose[key]
                k.paw(side, kind, pos, pitch, yw)
    return k


# ---- entry archetypes (D-021) --------------------------------------------------------------------
# name -> a zero-argument function returning the pose dict. Each is read by BOTH the clip that ends in
# it and the clip that opens on it, so the pair can never drift apart.

def pounce_land_pose():
    """The sprawl at the end of a Chain Pounce: forequarters down and forward over braced forepaws,
    hindquarters still high and trailing, head thrown forward past the shoulders. Both
    `chain_pounce` (its landing beat) and `chain_pounce_miss` (its frame 0) read this."""
    return merge(stance(),
                 root=(0.0, 0.0, -0.24), pelvis=(-14, 0, 0), spine1=(-8, 0, 0), spine2=(-2, 0, 0),
                 chest=(16, 0, 0), neck1=(20, 0, 0), neck2=(12, 0, 0), head=(-6, 0, 0), jaw=(16, 0, 0),
                 tail1=(-16, 0, 0), tail2=(-20, 0, 0), tail3=(-14, 0, 0), collar=(-14, 0, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.34, out=0.10), -18, 0),
                 fore_r=(paw_at("fore", "R", fwd=0.30, out=0.10), -18, 0),
                 hind_l=(paw_at("hind", "L", fwd=-0.22), 12, 0),
                 hind_r=(paw_at("hind", "R", fwd=-0.26), 12, 0))


def rush_impact_pose():
    """The last frame of the Shoulder Rush's active window - the hound at full stretch, collar down,
    still running. `shoulder_rush` writes this verbatim at c1 and `shoulder_rush_wall` opens on it,
    THEN checks into the wall over its first frames.

    The first pass made this the wall-impact pose itself, which no clip ever produced: the rush ended
    on a gallop beat, so the stagger opened 239 deg from the pose it is entered from. A branch clip's
    entry is the pose of the clip it branches OUT of, not the pose of the event that caused it."""
    return merge(stance(), root=(0.0, 0.0, -0.10),
                 pelvis=(-4, 0, 0), spine1=(-2, 0, 0), spine2=(0, 0, 0), chest=(8, 0, 0),
                 neck1=(16, 0, 0), neck2=(10, 0, 0), head=(-10, 0, 0), jaw=(8, 0, 0),
                 ear_l=(-18, 0, 0), collar=(-16, 0, 0),
                 tail1=(-14, 0, 0), tail2=(-18, 0, 0), tail3=(-14, 0, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.0), -16, 0),
                 fore_r=(paw_at("fore", "R", fwd=0.0), -16, 0),
                 hind_l=(paw_at("hind", "L", fwd=0.0), 14, 0),
                 hind_r=(paw_at("hind", "R", fwd=0.0), 14, 0))


def dormant_pose():
    """The Dormant crouch under the bell arch, before the encounter begins: forequarters folded down
    over the paws, head on the floor, collar slack. `dormant_loop` holds it and `intro` rises out of
    it, so the intro's frame 0 is this and not the idle stance."""
    return merge(stance(), root=(0, 0.16, -0.54),
                 pelvis=(10, 0, 0), spine1=(10, 0, 0), spine2=(10, 0, 0), chest=(22, 0, 0),
                 neck1=(34, 0, 0), neck2=(26, 0, 0), head=(6, 0, 0), jaw=(0, 0, 0),
                 ear_l=(-34, 0, 0), collar=(-6, 0, 0),
                 tail1=(18, 0, 0), tail2=(22, 0, 0), tail3=(18, 0, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.28, out=0.10, lift=-0.02), -22, 0),
                 fore_r=(paw_at("fore", "R", fwd=0.24, out=0.10, lift=-0.02), -22, 0),
                 hind_l=(paw_at("hind", "L", fwd=0.20, lift=-0.02), 14, 0),
                 hind_r=(paw_at("hind", "R", fwd=0.18, lift=-0.02), 14, 0))


def circle_run_pose():
    """Mid-Dragging-Circle: the hound running an arc, body banked into the turn, head turned inward
    to keep the player, chain streaming behind. `dragging_circle` holds this and `chain_reversal`
    opens on it."""
    return merge(stance(),
                 root=(0.0, 0.0, -0.06), yaw=0.0,
                 pelvis=(0, -6, 10), spine1=(-2, -8, 12), spine2=(-2, -10, 12), chest=(0, -12, 10),
                 neck1=(6, -22, 6), neck2=(4, -18, 4), head=(-6, -14, 0), jaw=(6, 0, 0),
                 tail1=(2, 20, 0), tail2=(4, 26, 0), tail3=(2, 20, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.30, out=0.04, lift=0.16), -10, -14),
                 fore_r=(paw_at("fore", "R", fwd=-0.10, out=0.10), 4, -14),
                 hind_l=(paw_at("hind", "L", fwd=-0.16, out=0.02), 6, -12),
                 hind_r=(paw_at("hind", "R", fwd=0.24, out=0.08, lift=0.14), -8, -12))


def p2_settle_pose():
    """The last frame of the phase transition, and therefore frame 0 of the Phase Two idle: the collar
    is broken and the chain is short, so the head rides lower and further forward and the whole animal
    is coiled rather than standing square."""
    return merge(stance(),
                 root=(0.0, 0.0, -0.10),
                 pelvis=(6, 0, 0), spine1=(4, 0, 0), spine2=(2, 0, 0), chest=(2, 0, 0),
                 neck1=(14, 0, 0), neck2=(10, 0, 0), head=(-8, 0, 0), jaw=(5, 0, 0),
                 ear_l=(-12, 0, 0), tail1=(-4, 0, 0), tail2=(-6, 0, 0), tail3=(-4, 0, 0),
                 collar=(-6, 0, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.10, out=0.05), 0, 0),
                 fore_r=(paw_at("fore", "R", fwd=0.06, out=0.05), 0, 0),
                 hind_l=(paw_at("hind", "L", fwd=-0.10), 0, 0),
                 hind_r=(paw_at("hind", "R", fwd=-0.12), 0, 0))


def break_down_pose():
    """Broken: forelegs buckled, the collar on the floor, the body lying SIDEWAYS to the player so the
    head and shoulder weak points are presented (spec s16.8). `break_enter` ends here; `break_loop`
    and `break_recover` both open here."""
    return merge(stance(),
                 root=(0.0, 0.10, -0.62), yaw=26.0,
                 pelvis=(-6, 0, -22), spine1=(-2, 0, -26), spine2=(2, 0, -30), chest=(14, 0, -34),
                 neck1=(26, -10, -30), neck2=(18, -14, -22), head=(4, -12, -16), jaw=(22, 0, 0),
                 ear_l=(-26, 0, 0), tail1=(-6, 10, 0), tail2=(-8, 14, 0), tail3=(-6, 10, 0),
                 collar=(-24, 0, -20),
                 fore_l=(paw_at("fore", "L", fwd=0.30, out=0.22, lift=-0.06), -30, 20),
                 fore_r=(paw_at("fore", "R", fwd=0.24, out=-0.02, lift=-0.06), -30, 20),
                 hind_l=(paw_at("hind", "L", fwd=0.02, out=0.20, lift=-0.04), -14, 22),
                 hind_r=(paw_at("hind", "R", fwd=-0.04, out=-0.04, lift=-0.04), -14, 22))


ENTRY_POSES = {
    "idle": stance,
    "blend": stance,          # cross-faded; entry_check holds these to their own loop seam
    "dormant": dormant_pose,
    "pounce_land": pounce_land_pose,
    "rush_impact": rush_impact_pose,
    "circle_run": circle_run_pose,
    "p2_settle": p2_settle_pose,
    "break_down": break_down_pose,
}


def entry_pose_for(clip, attack_id=None):
    """(archetype name, pose dict) for a clip, per morrowfang_clips.ENTRY_ARCHETYPE."""
    name = MC.entry_of(clip, attack_id)
    return name, ENTRY_POSES[name]()


# which hit-socket chains each attack uses (published to clips.json for the hit-shape baker)
HIT_CHAINS_FOR = {
    "morrowfang.p1.bell_jaw_snap": ["jaw"],
    "morrowfang.p1.foreclaw_rake": ["paw_l"],
    "morrowfang.p1.rake_bite_delay": ["paw_l", "jaw"],
    "morrowfang.p1.chain_pounce": ["shoulder", "paw_l", "paw_r"],
    "morrowfang.p1.chain_pounce_miss": [],
    "morrowfang.p1.dragging_circle": ["chain"],
    "morrowfang.p1.collar_toll": ["collar"],
    "morrowfang.p1.shoulder_rush": ["shoulder"],
    "morrowfang.p1.shoulder_rush_wall": [],
    "morrowfang.p2.twin_pounce": ["shoulder", "paw_l", "paw_r"],
    "morrowfang.p2.broken_toll": ["collar"],
    "morrowfang.p2.chain_reversal": ["chain"],
    "morrowfang.p2.first_toll_frenzy": ["paw_l", "paw_r", "jaw"],
}


# ---- writing helper ------------------------------------------------------------------------------

def write(pz, frames):
    """frames: [(frame, pose, interp, easing)] written in order."""
    for f, pose, interp, easing in frames:
        k = Key(int(f), interp, easing)
        apply_pose(k, pose)
        pz.key(k)


def row(clip):
    return MC.ATTACK_BY_ID[[a["attackId"] for a in MC.ATTACKS if a["clip"] == clip][0]]


def body_ticks(clip):
    return MC.ticks([s for c, s, _l, _k, _n in MC.BODY_CLIPS if c == clip][0])


def _atk_extra(r, entry, entry_name):
    return {"tellTick": r["tellTick"], "contactWindows": r["contactWindows"],
            "recoveryStartTick": r["recoveryStartTick"], "phase": r["phase"],
            "hitChains": HIT_CHAINS_FOR.get(r["attackId"], []),
            "recoveryAnimationTruth": r["ticks"] - r["recoveryStartTick"] + 1,
            "entryArchetype": entry, "entryPose": entry_name}


# ---- gaits ---------------------------------------------------------------------------------------
# phase offsets per limb and the duty factor (fraction of the cycle a paw is on the ground).
GAITS = {
    "walk":  ({"hind_L": 0.00, "fore_L": 0.25, "hind_R": 0.50, "fore_R": 0.75}, 0.66, 0.10),
    "trot":  ({"fore_L": 0.00, "hind_R": 0.00, "fore_R": 0.50, "hind_L": 0.50}, 0.46, 0.16),
    "gallop": ({"hind_L": 0.00, "hind_R": 0.12, "fore_L": 0.48, "fore_R": 0.60}, 0.34, 0.26),
}


def leg_offset(phase, stride, lift, duty):
    """(forward metres relative to the rest paw, lift metres) at a point in the cycle."""
    p = phase % 1.0
    if p < duty:
        u = p / duty
        return stride * (0.5 - u), 0.0
    u = (p - duty) / (1.0 - duty)
    return stride * (-0.5 + u), lift * math.sin(math.pi * u)


def loco_clip(pz, clip, gait, stride, side_stride=0.0, bob=0.05, samples=8, lean=0.0, kind="locomotion"):
    """An in-place gait loop. The clip does not travel; `stride` is recorded in clips.json and the
    motor scales playback by (its speed / the clip's speed) so the paws do not skate."""
    T = body_ticks(clip)
    phases, duty, lift = GAITS[gait]
    pz.begin(MC.clip_name(clip, True), T, True)
    beats = []
    for i in range(samples + 1):
        t = i / float(samples)
        f = int(round(t * T))
        base = stance()
        bobz = -bob * abs(math.sin(2 * math.pi * (t + 0.12))) if gait != "walk" else -bob * abs(math.sin(4 * math.pi * t))
        swing = math.sin(2 * math.pi * t)
        pose = merge(base,
                     root=(0.0, 0.0, base["root"][2] + bobz),
                     pelvis=(2 + 4 * swing, 0, 0), spine1=(1 + 3 * swing, 0, 0),
                     spine2=(0 + 2 * swing, 0, 0), chest=(-2 - 3 * swing, 0, 0),
                     neck1=(7 + lean, 2 * swing, 0), neck2=(5, 1.5 * swing, 0), head=(-5 - lean * 0.5, 0, 0),
                     tail1=(8 - 6 * swing, 4 * swing, 0), tail2=(10 - 8 * swing, 6 * swing, 0),
                     tail3=(8 - 6 * swing, 5 * swing, 0))
        for limb, ph in phases.items():
            k, side = limb.split("_")
            fwd, lz = leg_offset(t + ph, stride, lift, duty)
            out = side_stride * (0.5 - ((t + ph) % 1.0)) if side_stride else 0.0
            pose["%s_%s" % (k, side.lower())] = (paw_at(k, side, fwd=fwd, out=out, lift=lz),
                                                 -14 * (lz / max(1e-6, lift)) if lz > 0 else 4, 0)
        beats.append((f, pose, "BEZIER", "AUTO"))
    write(pz, beats)
    return pz.end(policy="none", kind=kind, entry="blend", entry_pose="self loop seam",
                  extra={"metresPerCycle": stride if not side_stride else side_stride,
                         "gait": gait, "inPlace": True,
                         "blendIn": "cross-fade from idle_loop or another gait; never cut"})


# ---- idles ---------------------------------------------------------------------------------------

def idle_loop(pz):
    """THE DEFAULT STATE. Every state machine boots here. Breath, a slow front-to-rear weight rock,
    one ear turning; the chain settles behind through the baked follower."""
    T = body_ticks("idle_loop")
    pz.begin(MC.clip_name("idle_loop", True), T, True)
    beats = []
    for i in range(9):
        t = i / 8.0
        a = math.sin(2 * math.pi * t)
        b = math.sin(4 * math.pi * t)
        base = stance()
        pose = merge(base,
                     root=(0.0, 0.012 * a, base["root"][2] - 0.016 * abs(b)),
                     chest=(-2 - 1.6 * b, 0, 0.8 * a), spine2=(0.8 * b, 0, 0.6 * a),
                     neck1=(7 + 2.2 * a, 1.5 * a, 0), neck2=(5 + 1.4 * a, 1.0 * a, 0),
                     head=(-5 - 1.8 * a, 2.2 * a, 0),
                     ear_l=(-4 * b, 6 * a, 0), ear_r=(2 * b, -3 * a, 0),
                     tail1=(8 + 3 * a, 4 * a, 0), tail2=(10 + 4 * a, 6 * a, 0), tail3=(8 + 3 * a, 5 * a, 0),
                     collar=(1.5 * a, 0, 2.0 * a))
        beats.append((int(round(t * T)), pose, "SINE", "EASE_IN_OUT"))
    write(pz, beats)
    return pz.end(policy="none", kind="idle", entry="idle", entry_pose="stance",
                  extra={"isDefault": True,
                         "note": "the encounter's default state; never boot a controller into death"})


def idle_alert_loop(pz):
    T = body_ticks("idle_alert_loop")
    pz.begin(MC.clip_name("idle_alert_loop", True), T, True)
    beats = []
    for i in range(9):
        t = i / 8.0
        a = math.sin(2 * math.pi * t)
        scrape = max(0.0, math.sin(2 * math.pi * (t - 0.15)))
        base = stance()
        if i in (0, 8):
            # frame 0 (== the loop seam) is the stance exactly, so the cross-fade from idle_loop has
            # nothing to absorb and the loop closes on itself
            beats.append((int(round(t * T)), base, "SINE", "EASE_IN_OUT"))
            continue
        pose = merge(base,
                     root=(0.0, 0.0, base["root"][2] - 0.010 * abs(a)),
                     chest=(-3 - 1.0 * a, 3 * a, 0), neck1=(9, 9 * a, 0), neck2=(6, 7 * a, 0),
                     head=(-7, 11 * a, 0), jaw=(2 + 2 * a, 0, 0),
                     ear_l=(-10 * abs(a), 10 * a, 0), ear_r=(4 * a, -4 * a, 0),
                     tail1=(6, 8 * a, 0), tail2=(8, 11 * a, 0), tail3=(6, 9 * a, 0),
                     fore_r=(paw_at("fore", "R", fwd=0.16 * scrape, lift=0.10 * scrape), -12 * scrape, 0))
        beats.append((int(round(t * T)), pose, "SINE", "EASE_IN_OUT"))
    write(pz, beats)
    return pz.end(policy="none", kind="idle", entry="blend", entry_pose="self loop seam")


def idle_p2_loop(pz):
    """Phase Two idle. Frame 0 is `p2_settle`, the pose the transition ends on (D-021)."""
    T = body_ticks("idle_p2_loop")
    entry, base = "p2_settle", p2_settle_pose()
    pz.begin(MC.clip_name("idle_p2_loop", True), T, True)
    beats = []
    for i in range(9):
        t = i / 8.0
        a = math.sin(2 * math.pi * t)
        b = math.sin(4 * math.pi * t)
        pose = merge(base,
                     root=(0.0, 0.010 * a, base["root"][2] - 0.020 * abs(b)),
                     chest=(2 - 2.4 * b, 0, 1.2 * a), neck1=(14 + 3 * a, 2 * a, 0),
                     head=(-8 - 2.5 * a, 3 * a, 0), jaw=(5 + 3 * abs(b), 0, 0),
                     ear_l=(-12 - 5 * b, 7 * a, 0), collar=(-6 + 3 * a, 0, 3 * a))
        beats.append((int(round(t * T)), pose, "SINE", "EASE_IN_OUT"))
    write(pz, beats)
    return pz.end(policy="none", kind="idle", entry=entry, entry_pose="p2_settle_pose")


def turn_clip(pz, clip, deg):
    T = body_ticks(clip)
    pz.begin(MC.clip_name(clip), T, False)
    s = 1.0 if deg > 0 else -1.0
    st = stance()
    beats = [
        (0, st, "BEZIER", "EASE_IN"),
        (int(T * 0.28), merge(st, yaw=deg * 0.18, root=(0, 0, st["root"][2] - 0.04),
                              chest=(-2, deg * 0.12, -s * 5), neck1=(7, deg * 0.30, 0), head=(-5, deg * 0.22, 0),
                              fore_l=(paw_at("fore", "L", fwd=0.16 * s, out=0.06, lift=0.13), -12, deg * 0.2),
                              fore_r=(paw_at("fore", "R", fwd=-0.10 * s, out=0.02), 4, deg * 0.2)), "BEZIER", "AUTO"),
        (int(T * 0.62), merge(st, yaw=deg * 0.66, root=(0, 0, st["root"][2] - 0.05),
                              chest=(-2, deg * 0.20, -s * 4), neck1=(7, deg * 0.34, 0), head=(-5, deg * 0.26, 0),
                              tail1=(8, -deg * 0.30, 0), tail2=(10, -deg * 0.40, 0), tail3=(8, -deg * 0.32, 0),
                              hind_l=(paw_at("hind", "L", fwd=0.10 * s, out=0.05, lift=0.10), -8, deg * 0.4),
                              hind_r=(paw_at("hind", "R", fwd=-0.08 * s, out=0.02), 4, deg * 0.4)), "BEZIER", "AUTO"),
        (T, merge(st, yaw=deg), "BEZIER", "EASE_IN_OUT"),
    ]
    write(pz, beats)
    return pz.end(policy="none", kind="locomotion", entry="idle", entry_pose="stance",
                  extra={"turnDegrees": deg})


# ---- attacks -------------------------------------------------------------------------------------

def bell_jaw_snap(pz):
    """Quick close-range check. Tell (spec s16.5): mouth closes, head pulls back 0.15 m, ONE dry
    collar click, weight shifts to the rear paws."""
    r = row("bell_jaw_snap")
    T, tell = r["ticks"], r["tellTick"]
    c0, c1 = r["contactWindows"][0]
    st = stance()
    cocked = merge(st, root=(0, 0.09, st["root"][2] - 0.03),
                   pelvis=(-4, 0, 0), spine1=(-3, 0, 0), spine2=(-2, 0, 0), chest=(-8, 0, 0),
                   neck1=(-9, 0, 0), neck2=(-7, 0, 0), head=(4, 0, 0), jaw=(-5, 0, 0),
                   ear_l=(-16, 0, 0), collar=(6, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=-0.05), 3, 0), fore_r=(paw_at("fore", "R", fwd=-0.05), 3, 0),
                   hind_l=(paw_at("hind", "L", fwd=0.10), -4, 0), hind_r=(paw_at("hind", "R", fwd=0.10), -4, 0))
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [
        (0, st, "BEZIER", "EASE_IN"),
        (tell - 5, cocked, "BEZIER", "AUTO"),
        (tell, merge(cocked, jaw=(12, 0, 0)), "LINEAR", "AUTO"),
        (c0, merge(cocked, root=(0, 0.05, st["root"][2] - 0.05), neck1=(6, 0, 0), neck2=(4, 0, 0),
                   head=(-4, 0, 0), jaw=(34, 0, 0), chest=(2, 0, 0)), "LINEAR", "AUTO"),
        (c0 + 4, merge(st, root=(0, -0.20, st["root"][2] - 0.07), chest=(10, 0, 0), neck1=(16, 0, 0),
                       neck2=(10, 0, 0), head=(-6, 0, 0), jaw=(30, 0, 0),
                       fore_l=(paw_at("fore", "L", fwd=0.12), -6, 0), fore_r=(paw_at("fore", "R", fwd=0.12), -6, 0)),
         "LINEAR", "AUTO"),
        (c1, merge(st, root=(0, -0.35, st["root"][2] - 0.06), chest=(13, 0, 0), neck1=(19, 0, 0),
                   neck2=(12, 0, 0), head=(-6, 0, 0), jaw=(0, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=0.20), -8, 0), fore_r=(paw_at("fore", "R", fwd=0.20), -8, 0)),
         "BEZIER", "EASE_OUT"),
        (c1 + 8, merge(st, root=(0, -0.34, st["root"][2] - 0.09), chest=(16, 0, 0), neck1=(22, 0, 0),
                       head=(-2, 0, 0), jaw=(4, 0, 0), ear_l=(-8, 0, 0),
                       fore_l=(paw_at("fore", "L", fwd=0.22), -8, 0), fore_r=(paw_at("fore", "R", fwd=0.22), -8, 0)),
         "BEZIER", "EASE_IN_OUT"),
        (T - 16, merge(st, root=(0, -0.24, st["root"][2] - 0.05), chest=(6, 0, 0), neck1=(12, 0, 0),
                       head=(-5, 0, 0), jaw=(2, 0, 0),
                       fore_l=(paw_at("fore", "L", fwd=0.14), -3, 0), fore_r=(paw_at("fore", "R", fwd=0.14), -3, 0)),
         "BEZIER", "AUTO"),
        (T, merge(st, root=(0, -0.35, st["root"][2]),
                  fore_l=(paw_at("fore", "L", fwd=0.20), 0, 0), fore_r=(paw_at("fore", "R", fwd=0.20), 0, 0),
                  hind_l=(paw_at("hind", "L", fwd=0.18), 0, 0), hind_r=(paw_at("hind", "R", fwd=0.18), 0, 0)),
         "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="idle", entry_pose="stance", extra=_atk_extra(r, "idle", "stance"))


def _rake_beats(st, tell, c0, c1, mirror=1.0, lunge=0.30, side=0.20):
    """The Foreclaw Rake arc, shared by `foreclaw_rake`, the first two steps of the frenzy and the
    rake half of `rake_bite_delay`. mirror=+1 rakes with the LEFT paw, -1 with the right."""
    m = mirror
    near, far = ("L", "R") if m > 0 else ("R", "L")
    up = merge(st, root=(-0.06 * m, 0.04, st["root"][2] - 0.03),
               pelvis=(-2, -4 * m, 6 * m), spine1=(-2, -5 * m, 8 * m), spine2=(-1, -6 * m, 10 * m),
               chest=(-6, -8 * m, 14 * m), neck1=(2, -14 * m, 6 * m), neck2=(2, -10 * m, 4 * m),
               head=(-4, -8 * m, 0), jaw=(6, 0, 0), ear_l=(-14, 0, 0), collar=(4, 0, 6 * m),
               tail1=(6, 14 * m, 0), tail2=(8, 18 * m, 0), tail3=(6, 14 * m, 0))
    up["%s_%s" % ("fore", near.lower())] = (paw_at("fore", near, fwd=-0.26, out=0.22, lift=0.54), -30, -22 * m)
    up["%s_%s" % ("fore", far.lower())] = (paw_at("fore", far, fwd=0.04, out=0.02), 2, 0)
    up["%s_%s" % ("hind", near.lower())] = (paw_at("hind", near, fwd=-0.06), 4, 0)
    up["%s_%s" % ("hind", far.lower())] = (paw_at("hind", far, fwd=-0.02), 4, 0)

    def sweep(u, root_y, root_x, roll, lift, out, fwd, yaw):
        pose = merge(st, root=(root_x, root_y, st["root"][2] - 0.05),
                     pelvis=(0, 4 * m * u, -4 * m * u), spine1=(-1, 6 * m * u, -6 * m * u),
                     spine2=(0, 8 * m * u, -8 * m * u), chest=(2, 12 * m * u, -12 * m * u),
                     neck1=(8, 16 * m * u, -6 * m * u), neck2=(6, 12 * m * u, -4 * m * u),
                     head=(-4, 10 * m * u, 0), jaw=(10, 0, 0), ear_l=(-8, 0, 0),
                     tail1=(4, -10 * m * u, 0), tail2=(6, -14 * m * u, 0), tail3=(4, -10 * m * u, 0),
                     collar=(-4, 0, -8 * m * u))
        pose["%s_%s" % ("fore", near.lower())] = (paw_at("fore", near, fwd=fwd, out=out, lift=lift), -18, yaw * m)
        pose["%s_%s" % ("fore", far.lower())] = (paw_at("fore", far, fwd=0.06 * u, out=0.02), 2, 0)
        pose["%s_%s" % ("hind", near.lower())] = (paw_at("hind", near, fwd=-0.02), 4, 0)
        pose["%s_%s" % ("hind", far.lower())] = (paw_at("hind", far, fwd=0.0), 4, 0)
        return pose

    mid = (c0 + c1) // 2
    return up, [
        (tell - 6, up, "BEZIER", "AUTO"),
        (tell, merge(up, jaw=(14, 0, 0)), "LINEAR", "AUTO"),
        (c0, sweep(0.2, -lunge * 0.20, -side * 0.20 * m, 0, 0.46, 0.30, 0.30, -34), "LINEAR", "AUTO"),
        (mid, sweep(0.6, -lunge * 0.60, side * 0.10 * m, 0, 0.38, -0.10, 0.50, 26), "LINEAR", "AUTO"),
        (c1, sweep(1.0, -lunge, side * m, 0, 0.28, -0.62, 0.32, 62), "BEZIER", "EASE_OUT"),
    ]


def foreclaw_rake(pz):
    """Broad dodge/guard test. Tell: near shoulder RISES, paw opens, chain swings opposite; 125 deg
    sweep; tracking ends before contact."""
    r = row("foreclaw_rake")
    T = r["ticks"]
    c0, c1 = r["contactWindows"][0]
    st = stance()
    _up, beats = _rake_beats(st, r["tellTick"], c0, c1, mirror=1.0, lunge=r["travel"], side=r["side"])
    over = merge(st, root=(r["side"] * 1.05, -r["travel"], st["root"][2] - 0.07),
                 chest=(6, 16, -14), neck1=(12, 20, -8), neck2=(8, 15, -5), head=(-2, 13, 0), jaw=(6, 0, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.24, out=-0.74, lift=0.14), -10, 70),
                 fore_r=(paw_at("fore", "R", fwd=0.08, out=0.02), 2, 0))
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [(0, st, "BEZIER", "EASE_IN")] + beats + [
        (c1 + 10, over, "BEZIER", "EASE_IN_OUT"),
        (int(c1 + (T - c1) * 0.55), merge(st, root=(r["side"] * 0.6, -r["travel"] * 0.8, st["root"][2] - 0.04),
                                          chest=(2, 8, -6), neck1=(8, 10, -3), head=(-4, 6, 0),
                                          fore_l=(paw_at("fore", "L", fwd=0.18, out=-0.30, lift=0.05), -6, 34),
                                          fore_r=(paw_at("fore", "R", fwd=0.10, out=0.02), 2, 0)), "BEZIER", "AUTO"),
        (T, merge(st, root=(r["side"], -r["travel"], st["root"][2]),
                  fore_l=(paw_at("fore", "L", fwd=0.10, out=-0.06), 0, 0),
                  fore_r=(paw_at("fore", "R", fwd=0.10, out=0.0), 0, 0),
                  hind_l=(paw_at("hind", "L", fwd=0.08), 0, 0), hind_r=(paw_at("hind", "R", fwd=0.08), 0, 0)),
         "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="idle", entry_pose="stance", extra=_atk_extra(r, "idle", "stance"))


def rake_bite_delay(pz):
    """Rake, a 0.34 s authored pause, then a bite from the OPPOSITE side. The pause is a real held
    pose with the head cocked across the body - the two-click collar cue lands on it."""
    r = row("rake_bite_delay")
    T = r["ticks"]
    (c0, c1), (b0, b1) = r["contactWindows"]
    st = stance()
    _up, beats = _rake_beats(st, r["tellTick"], c0, c1, mirror=1.0, lunge=0.24, side=0.16)
    hold = merge(st, root=(0.16, -0.24, st["root"][2] - 0.06),
                 pelvis=(-2, -6, 4), spine1=(-2, -8, 6), spine2=(-1, -10, 8), chest=(-6, -14, 10),
                 neck1=(-6, -20, 4), neck2=(-5, -16, 2), head=(3, -12, 0), jaw=(-4, 0, 0),
                 ear_l=(-18, 0, 0), collar=(8, 0, 4),
                 fore_l=(paw_at("fore", "L", fwd=0.12, out=-0.20), 0, 20),
                 fore_r=(paw_at("fore", "R", fwd=-0.04, out=0.06), 3, 0))
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [(0, st, "BEZIER", "EASE_IN")] + beats + [
        (c1 + 8, merge(hold, jaw=(2, 0, 0)), "BEZIER", "EASE_IN_OUT"),
        (b0 - 6, hold, "LINEAR", "AUTO"),
        (b0, merge(hold, root=(0.16, -0.36, st["root"][2] - 0.07), neck1=(8, -6, 0), neck2=(5, -4, 0),
                   head=(-4, -2, 0), jaw=(34, 0, 0), chest=(2, -4, 4)), "LINEAR", "AUTO"),
        (b1, merge(st, root=(0.16, -0.45, st["root"][2] - 0.06), chest=(12, 0, 0), neck1=(18, 0, 0),
                   neck2=(11, 0, 0), head=(-6, 0, 0), jaw=(0, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=0.18), -6, 0), fore_r=(paw_at("fore", "R", fwd=0.18), -6, 0)),
         "BEZIER", "EASE_OUT"),
        (b1 + 10, merge(st, root=(0.16, -0.44, st["root"][2] - 0.09), chest=(16, 0, 0), neck1=(22, 0, 0),
                        head=(-2, 0, 0), jaw=(6, 0, 0),
                        fore_l=(paw_at("fore", "L", fwd=0.22), -8, 0), fore_r=(paw_at("fore", "R", fwd=0.22), -8, 0)),
         "BEZIER", "EASE_IN_OUT"),
        (T - 14, merge(st, root=(0.16, -0.40, st["root"][2] - 0.04), chest=(6, 0, 0), neck1=(12, 0, 0),
                       fore_l=(paw_at("fore", "L", fwd=0.16), -3, 0), fore_r=(paw_at("fore", "R", fwd=0.16), -3, 0)),
         "BEZIER", "AUTO"),
        (T, merge(st, root=(0.16, -0.45, st["root"][2]),
                  fore_l=(paw_at("fore", "L", fwd=0.20), 0, 0), fore_r=(paw_at("fore", "R", fwd=0.20), 0, 0),
                  hind_l=(paw_at("hind", "L", fwd=0.18), 0, 0), hind_r=(paw_at("hind", "R", fwd=0.18), 0, 0)),
         "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="idle", entry_pose="stance", extra=_atk_extra(r, "idle", "stance"))


def _pounce_beats(st, tell, c0, c1, travel, start_frame=0, gather=None):
    """One Chain Pounce: compression tell -> launch -> flight -> the landing sprawl. The landing beat
    IS pounce_land_pose (with the clip's travel on Root), which is the pose chain_pounce_miss opens
    on; the planar part of Root is stripped at export so the two frame-0 poses agree (D-021)."""
    land = pounce_land_pose()
    crouch = merge(st, root=(0, 0.10, st["root"][2] - 0.30),
                   pelvis=(10, 0, 0), spine1=(8, 0, 0), spine2=(6, 0, 0), chest=(6, 0, 0),
                   neck1=(14, 0, 0), neck2=(9, 0, 0), head=(-10, 0, 0), jaw=(6, 0, 0),
                   ear_l=(-20, 0, 0), collar=(4, 0, 0),
                   tail1=(16, 0, 0), tail2=(20, 0, 0), tail3=(16, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=-0.10, out=0.08), 8, 0),
                   fore_r=(paw_at("fore", "R", fwd=-0.10, out=0.08), 8, 0),
                   hind_l=(paw_at("hind", "L", fwd=0.34), -10, 0),
                   hind_r=(paw_at("hind", "R", fwd=0.34), -10, 0))
    launch = merge(st, root=(0, -travel * 0.10, st["root"][2] + 0.30),
                   pelvis=(-16, 0, 0), spine1=(-12, 0, 0), spine2=(-8, 0, 0), chest=(-4, 0, 0),
                   neck1=(0, 0, 0), neck2=(0, 0, 0), head=(-6, 0, 0), jaw=(26, 0, 0),
                   ear_l=(-14, 0, 0), tail1=(-22, 0, 0), tail2=(-26, 0, 0), tail3=(-20, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=0.44, lift=0.40), -34, 0),
                   fore_r=(paw_at("fore", "R", fwd=0.40, lift=0.40), -34, 0),
                   hind_l=(paw_at("hind", "L", fwd=-0.34, lift=0.24), 26, 0),
                   hind_r=(paw_at("hind", "R", fwd=-0.34, lift=0.24), 26, 0))
    fly = merge(launch, root=(0, -travel * 0.55, st["root"][2] + 0.52),
                pelvis=(-10, 0, 0), chest=(2, 0, 0), neck1=(8, 0, 0), head=(-8, 0, 0), jaw=(32, 0, 0),
                fore_l=(paw_at("fore", "L", fwd=0.52, lift=0.46), -40, 0),
                fore_r=(paw_at("fore", "R", fwd=0.48, lift=0.46), -40, 0),
                hind_l=(paw_at("hind", "L", fwd=-0.20, lift=0.38), 20, 0),
                hind_r=(paw_at("hind", "R", fwd=-0.20, lift=0.38), 20, 0))
    landed = merge(land, root=(0, -travel, land["root"][2]))
    lo = int(round(lerp(tell, c0, 0.30)))
    return crouch, [
        (start_frame + max(1, int((tell - start_frame) * 0.55)), merge(crouch, root=(0, 0.06, st["root"][2] - 0.18)),
         "BEZIER", "AUTO"),
        (tell - 4, crouch, "BEZIER", "AUTO"),
        (tell, crouch, "LINEAR", "AUTO"),
        (lo, launch, "LINEAR", "AUTO"),
        (int(round(lerp(lo, c0, 0.55))), fly, "LINEAR", "AUTO"),
        (c0, landed, "BEZIER", "EASE_OUT"),
        (c1, merge(landed, root=(0, -travel, land["root"][2] - 0.04), chest=(20, 0, 0), neck1=(24, 0, 0),
                   jaw=(6, 0, 0)), "BEZIER", "AUTO"),
    ], landed


def chain_pounce(pz):
    """Primary gap closer. Tell: chest lowers, rear legs compress, the chain draws TAUT across the
    floor (fed to the chain follower as a virtual backward velocity through the wind-up)."""
    r = row("chain_pounce")
    T, tell = r["ticks"], r["tellTick"]
    c0, c1 = r["contactWindows"][0]
    st = stance()
    travel = r["travel"]
    _crouch, beats, landed = _pounce_beats(st, tell, c0, c1, travel)

    def taut(f):
        if f < tell * 0.4:
            return Vector((0, 0, 0))
        if f <= tell:
            return Vector((0, 0.024, 0))       # pulls the chain straight back along the launch line
        return Vector((0, 0, 0))

    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [(0, st, "BEZIER", "EASE_IN")] + beats + [
        (c1 + 14, merge(landed, root=(0, -travel, st["root"][2] - 0.14), pelvis=(-2, 0, 0), chest=(10, 0, 0),
                        neck1=(16, 0, 0), neck2=(10, 0, 0), head=(-4, 0, 0), jaw=(4, 0, 0),
                        fore_l=(paw_at("fore", "L", fwd=0.20, out=0.06), -8, 0),
                        fore_r=(paw_at("fore", "R", fwd=0.16, out=0.06), -8, 0),
                        hind_l=(paw_at("hind", "L", fwd=-0.06), 6, 0),
                        hind_r=(paw_at("hind", "R", fwd=-0.08), 6, 0)), "BEZIER", "EASE_IN_OUT"),
        (T - 18, merge(st, root=(0, -travel, st["root"][2] - 0.06), chest=(4, 0, 0), neck1=(10, 0, 0),
                       fore_l=(paw_at("fore", "L", fwd=0.10), -3, 0), fore_r=(paw_at("fore", "R", fwd=0.08), -3, 0)),
         "BEZIER", "AUTO"),
        (T, merge(st, root=(0, -travel, st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack", chain_velocity=taut,
                  entry="idle", entry_pose="stance",
                  extra=dict(_atk_extra(r, "idle", "stance"),
                             launchLockTick=int(round(c0 - 0.15 * 60)), exitPose="pounce_land"))


def chain_pounce_miss(pz):
    """The 1.15 s miss recovery. Frame 0 is `pounce_land` - the sprawl chain_pounce ends its landing
    on - NOT the idle stance (D-021)."""
    r = row("chain_pounce_miss")
    T = r["ticks"]
    st = stance()
    land = pounce_land_pose()
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [
        (0, land, "BEZIER", "EASE_OUT"),
        (10, merge(land, root=(0, -0.22, land["root"][2] - 0.06), chest=(22, 0, -6), neck1=(26, -6, 0),
                   head=(-2, -6, 0), jaw=(20, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=0.52, out=0.14), -26, -8),
                   fore_r=(paw_at("fore", "R", fwd=0.46, out=0.12), -26, -8)), "BEZIER", "AUTO"),
        (26, merge(st, root=(0, -0.34, st["root"][2] - 0.20), pelvis=(-8, 12, -8), spine1=(-4, 14, -8),
                   spine2=(0, 14, -6), chest=(12, 14, -6), neck1=(18, 10, 0), head=(-4, 6, 0), jaw=(10, 0, 0),
                   tail1=(-10, -16, 0), tail2=(-12, -20, 0), tail3=(-8, -16, 0),
                   fore_l=(paw_at("fore", "L", fwd=0.44, out=0.20), -18, -14),
                   fore_r=(paw_at("fore", "R", fwd=0.30, out=0.06), -14, -14),
                   hind_l=(paw_at("hind", "L", fwd=0.06, out=0.10), 6, -10),
                   hind_r=(paw_at("hind", "R", fwd=-0.02), 6, -10)), "BEZIER", "AUTO"),
        (46, merge(st, root=(0, -0.38, st["root"][2] - 0.10), chest=(6, 6, -2), neck1=(12, 4, 0),
                   head=(-5, 2, 0), jaw=(4, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=0.24, out=0.08), -8, -6),
                   fore_r=(paw_at("fore", "R", fwd=0.18), -8, -6)), "BEZIER", "AUTO"),
        (T, merge(st, root=(0, -0.40, st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(policy="xz", attack=r, kind="recovery", entry="pounce_land",
                  entry_pose="pounce_land_pose", extra=_atk_extra(r, "pounce_land", "pounce_land_pose"))


def dragging_circle(pz):
    """A 180-270 degree arc around the player with the chain dragging a visible floor trail. The run
    inside the arc is the `circle_run` archetype, which is also where chain_reversal starts."""
    r = row("dragging_circle")
    T, tell = r["ticks"], r["tellTick"]
    c0, c1 = r["contactWindows"][0]
    st = stance()
    run = circle_run_pose()
    total_yaw = 210.0
    beats = [(0, st, "BEZIER", "EASE_IN"),
             (tell - 8, merge(st, root=(0, 0, st["root"][2] - 0.08), chest=(-4, -8, 8), neck1=(4, -16, 4),
                              head=(-6, -12, 0), ear_l=(-16, 0, 0)), "BEZIER", "AUTO"),
             (tell, run, "LINEAR", "AUTO")]
    n = 7
    for i in range(1, n + 1):
        u = i / float(n)
        f = int(round(lerp(c0, c1, u)))
        swing = math.sin(2 * math.pi * u * 2.5)
        pose = merge(run, yaw=total_yaw * ease(u),
                     root=(r["side"] * ease(u), 0.0, run["root"][2] - 0.03 * abs(swing)),
                     pelvis=(0 + 3 * swing, -6, 10), spine1=(-2 + 2 * swing, -8, 12),
                     chest=(0 - 3 * swing, -12, 10), neck1=(6, -22, 6), head=(-6, -14, 0),
                     fore_l=(paw_at("fore", "L", fwd=0.30 * swing, out=0.04, lift=max(0.0, 0.18 * swing)), -10, -14),
                     fore_r=(paw_at("fore", "R", fwd=-0.30 * swing, out=0.10, lift=max(0.0, -0.18 * swing)), 4, -14),
                     hind_l=(paw_at("hind", "L", fwd=-0.26 * swing, out=0.02, lift=max(0.0, -0.16 * swing)), 6, -12),
                     hind_r=(paw_at("hind", "R", fwd=0.26 * swing, out=0.08, lift=max(0.0, 0.16 * swing)), -8, -12))
        beats.append((f, pose, "BEZIER" if i in (1, n) else "LINEAR", "AUTO"))
    beats += [
        (int(lerp(c1, T, 0.45)), merge(st, yaw=total_yaw, root=(r["side"], 0, st["root"][2] - 0.05),
                                       chest=(-2, -6, 4), neck1=(6, -10, 2), head=(-5, -8, 0)), "BEZIER", "AUTO"),
        (T, merge(st, yaw=total_yaw, root=(r["side"], 0, st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ]
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, beats)
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="idle", entry_pose="stance",
                  extra=dict(_atk_extra(r, "idle", "stance"), arcDegrees=total_yaw, exitPose="circle_run"))


def _toll_beats(st, tell, rings, T, shards=None):
    """Collar Toll / Broken Toll: forelegs plant, the collar is drawn up, then the chest drops and
    slams it into the floor. Vulnerable after the last ring - the head stays down through recovery."""
    plant = merge(st, root=(0, 0.06, st["root"][2] + 0.05),
                  pelvis=(-6, 0, 0), spine1=(-6, 0, 0), spine2=(-6, 0, 0), chest=(-14, 0, 0),
                  neck1=(-18, 0, 0), neck2=(-14, 0, 0), head=(6, 0, 0), jaw=(-4, 0, 0),
                  ear_l=(-22, 0, 0), collar=(16, 0, 0),
                  tail1=(-6, 0, 0), tail2=(-8, 0, 0), tail3=(-6, 0, 0),
                  fore_l=(paw_at("fore", "L", fwd=0.06, out=0.14), -6, 0),
                  fore_r=(paw_at("fore", "R", fwd=0.06, out=0.14), -6, 0),
                  hind_l=(paw_at("hind", "L", fwd=0.04), 2, 0), hind_r=(paw_at("hind", "R", fwd=0.04), 2, 0))
    slam = merge(plant, root=(0, 0.0, st["root"][2] - 0.24),
                 pelvis=(6, 0, 0), spine1=(8, 0, 0), spine2=(10, 0, 0), chest=(24, 0, 0),
                 neck1=(30, 0, 0), neck2=(22, 0, 0), head=(-6, 0, 0), jaw=(18, 0, 0), collar=(-22, 0, 0),
                 tail1=(10, 0, 0), tail2=(12, 0, 0), tail3=(10, 0, 0))
    beats = [(tell - 8, plant, "BEZIER", "AUTO"), (tell, plant, "LINEAR", "AUTO")]
    for i, (a, b) in enumerate(rings):
        if i:
            lift = int(round(lerp(rings[i - 1][1], a, 0.55)))
            beats.append((lift, merge(plant, root=(0, 0.0, st["root"][2] - 0.02), collar=(12, 0, 0),
                                      chest=(-8, 0, 0), neck1=(-10, 0, 0), head=(2, 0, 0)), "BEZIER", "AUTO"))
            beats.append((a - 3, merge(plant, root=(0, 0.0, st["root"][2] + 0.02), collar=(15, 0, 0)),
                          "LINEAR", "AUTO"))
        beats.append((a, slam, "LINEAR", "AUTO"))
        beats.append((b, merge(slam, root=(0, 0.0, st["root"][2] - 0.20), collar=(-16, 0, 0)), "BEZIER", "EASE_OUT"))
    last = rings[-1][1]
    beats += [
        (last + 12, merge(slam, root=(0, 0.02, st["root"][2] - 0.16), chest=(20, 0, 0), neck1=(26, 0, 0),
                          head=(-4, 0, 0), jaw=(10, 0, 0), collar=(-8, 0, 0), ear_l=(-6, 0, 0)),
         "BEZIER", "EASE_IN_OUT"),
        (int(lerp(last, T, 0.60)), merge(st, root=(0, 0.02, st["root"][2] - 0.09), chest=(10, 0, 0),
                                         neck1=(14, 0, 0), head=(-5, 0, 0), jaw=(3, 0, 0)), "BEZIER", "AUTO"),
        (T, st, "BEZIER", "EASE_IN_OUT"),
    ]
    return beats


def collar_toll(pz):
    r = row("collar_toll")
    st = stance()
    pz.begin(MC.clip_name(r["clip"]), r["ticks"], False)
    write(pz, [(0, st, "BEZIER", "EASE_IN")] + _toll_beats(st, r["tellTick"], r["contactWindows"], r["ticks"]))
    return pz.end(contacts=r["contactWindows"], policy="none", attack=r, kind="attack",
                  entry="idle", entry_pose="stance", extra=_atk_extra(r, "idle", "stance"))


def broken_toll(pz):
    r = row("broken_toll")
    st = stance()
    pz.begin(MC.clip_name(r["clip"]), r["ticks"], False)
    write(pz, [(0, st, "BEZIER", "EASE_IN")] + _toll_beats(st, r["tellTick"], r["contactWindows"], r["ticks"]))
    return pz.end(contacts=r["contactWindows"], policy="none", attack=r, kind="attack",
                  entry="idle", entry_pose="stance",
                  extra=dict(_atk_extra(r, "idle", "stance"),
                             shardLaneTick=r["contactWindows"][0][1] + 1, shardLanes=3, shardsPerLane=4))


def shoulder_rush(pz):
    """Punishes long-range healing. Tell: one forepaw SCRAPES the floor and the bell-collar drops.
    Hitting the wall gives the 1.5 s stagger, which is the separate `shoulder_rush_wall` clip."""
    r = row("shoulder_rush")
    T, tell = r["ticks"], r["tellTick"]
    c0, c1 = r["contactWindows"][0]
    st = stance()
    travel = r["travel"]
    coil = merge(st, root=(0, 0.12, st["root"][2] - 0.14),
                 pelvis=(6, 0, 0), spine1=(4, 0, 0), spine2=(4, 0, 0), chest=(10, 0, 0),
                 neck1=(18, 0, 0), neck2=(12, 0, 0), head=(-10, 0, 0), jaw=(-2, 0, 0),
                 ear_l=(-24, 0, 0), collar=(-10, 0, 0),
                 tail1=(14, 0, 0), tail2=(18, 0, 0), tail3=(14, 0, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.10, out=0.10), -4, 0),
                 fore_r=(paw_at("fore", "R", fwd=-0.30, out=0.06, lift=0.06), 14, 0),
                 hind_l=(paw_at("hind", "L", fwd=0.20), -6, 0), hind_r=(paw_at("hind", "R", fwd=0.20), -6, 0))
    flat = merge(st, root=(0, 0, st["root"][2] - 0.10),
                 pelvis=(-4, 0, 0), spine1=(-2, 0, 0), spine2=(0, 0, 0), chest=(8, 0, 0),
                 neck1=(16, 0, 0), neck2=(10, 0, 0), head=(-10, 0, 0), jaw=(8, 0, 0),
                 ear_l=(-18, 0, 0), collar=(-16, 0, 0),
                 tail1=(-14, 0, 0), tail2=(-18, 0, 0), tail3=(-14, 0, 0))
    beats = [(0, st, "BEZIER", "EASE_IN"),
             (tell - 10, merge(coil, fore_r=(paw_at("fore", "R", fwd=0.16, out=0.06), -10, 0)), "BEZIER", "AUTO"),
             (tell - 3, coil, "BEZIER", "AUTO"),
             (tell, coil, "LINEAR", "AUTO")]
    n = 5
    for i in range(1, n + 1):
        u = i / float(n)
        f = int(round(lerp(c0, c1, u)))
        sw = math.sin(2 * math.pi * u * 2.0)
        if i == n:
            # the LAST active frame is the `rush_impact` archetype verbatim (plus this clip's travel):
            # it is the pose shoulder_rush_wall is entered from, so the two are one definition (D-021)
            beats.append((f, merge(rush_impact_pose(), root=(0, -travel, rush_impact_pose()["root"][2])),
                          "BEZIER", "AUTO"))
            continue
        beats.append((f, merge(flat, root=(0, -travel * ease(u), flat["root"][2] - 0.04 * abs(sw)),
                               pelvis=(-4 + 4 * sw, 0, 0), chest=(8 - 4 * sw, 0, 0),
                               fore_l=(paw_at("fore", "L", fwd=0.34 * sw, lift=max(0.0, 0.22 * sw)), -16, 0),
                               fore_r=(paw_at("fore", "R", fwd=0.30 * -sw, lift=max(0.0, -0.22 * sw)), -16, 0),
                               hind_l=(paw_at("hind", "L", fwd=-0.28 * sw, lift=max(0.0, -0.20 * sw)), 14, 0),
                               hind_r=(paw_at("hind", "R", fwd=-0.24 * sw, lift=max(0.0, 0.20 * sw)), 14, 0)),
                      "LINEAR", "AUTO"))
    beats += [
        (c1 + 12, merge(st, root=(0, -travel, st["root"][2] - 0.12), pelvis=(-10, 0, 0), chest=(-6, 0, 0),
                        neck1=(-4, 0, 0), head=(2, 0, 0), jaw=(12, 0, 0), collar=(10, 0, 0),
                        fore_l=(paw_at("fore", "L", fwd=0.30, out=0.10), -12, 0),
                        fore_r=(paw_at("fore", "R", fwd=0.24, out=0.10), -12, 0),
                        hind_l=(paw_at("hind", "L", fwd=-0.20), 10, 0), hind_r=(paw_at("hind", "R", fwd=-0.22), 10, 0)),
         "BEZIER", "EASE_OUT"),
        (int(lerp(c1, T, 0.60)), merge(st, root=(0, -travel, st["root"][2] - 0.05), chest=(-2, 0, 0),
                                       neck1=(4, 0, 0), head=(-3, 0, 0), jaw=(4, 0, 0),
                                       fore_l=(paw_at("fore", "L", fwd=0.16), -4, 0),
                                       fore_r=(paw_at("fore", "R", fwd=0.14), -4, 0)), "BEZIER", "AUTO"),
        (T, merge(st, root=(0, -travel, st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ]
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, beats)
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="idle", entry_pose="stance",
                  extra=dict(_atk_extra(r, "idle", "stance"), steerEndTick=int(round(c0 + (c1 - c0) / 3.0)),
                             wallExitPose="rush_impact"))


def shoulder_rush_wall(pz):
    """The 1.5 s wall stagger. Frame 0 is `rush_impact` - the frame the rush hits the wall (D-021)."""
    r = row("shoulder_rush_wall")
    T = r["ticks"]
    st = stance()
    imp = rush_impact_pose()
    check = merge(st, root=(0.10, -0.06, st["root"][2] - 0.16), yaw=-9.0,
                  pelvis=(-10, 6, -8), spine1=(-6, 8, -10), spine2=(-2, 10, -12), chest=(6, 12, -14),
                  neck1=(14, 16, -10), neck2=(10, 14, -6), head=(-2, 12, -4), jaw=(10, 0, 0),
                  tail1=(-12, -18, 0), tail2=(-14, -22, 0), tail3=(-10, -18, 0), collar=(-18, 0, -12),
                  fore_l=(paw_at("fore", "L", fwd=0.20, out=0.16), -14, 10),
                  fore_r=(paw_at("fore", "R", fwd=0.06, out=0.02), -6, 10),
                  hind_l=(paw_at("hind", "L", fwd=-0.10, out=0.12), 8, 6),
                  hind_r=(paw_at("hind", "R", fwd=-0.14, out=0.02), 8, 6))
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [
        (0, imp, "BEZIER", "EASE_OUT"),
        (5, check, "LINEAR", "AUTO"),
        (12, merge(check, root=(0.16, 0.18, imp["root"][2] - 0.06), yaw=-16, chest=(-4, 6, -20),
                   neck1=(-8, 10, -16), head=(6, 8, -8), jaw=(20, 0, 0), collar=(14, 0, -18)), "BEZIER", "AUTO"),
        (34, merge(st, root=(0.22, 0.24, st["root"][2] - 0.22), yaw=-22,
                   pelvis=(2, -6, -14), spine1=(4, -4, -16), spine2=(6, -2, -18), chest=(14, 2, -20),
                   neck1=(20, 6, -14), neck2=(14, 6, -10), head=(0, 4, -6), jaw=(14, 0, 0), ear_l=(-8, 0, 0),
                   collar=(-12, 0, -14),
                   fore_l=(paw_at("fore", "L", fwd=-0.10, out=0.26), 8, -16),
                   fore_r=(paw_at("fore", "R", fwd=0.06, out=-0.06), 4, -16),
                   hind_l=(paw_at("hind", "L", fwd=-0.06, out=0.20), 6, -18),
                   hind_r=(paw_at("hind", "R", fwd=-0.10, out=-0.04), 6, -18)), "BEZIER", "AUTO"),
        (58, merge(st, root=(0.16, 0.16, st["root"][2] - 0.14), yaw=-12, chest=(8, 0, -10),
                   neck1=(14, -4, -6), head=(-2, -2, -2), jaw=(8, 0, 0)), "BEZIER", "AUTO"),
        (T, merge(st, root=(0.10, 0.10, st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(policy="xz", attack=r, kind="recovery", entry="rush_impact",
                  entry_pose="rush_impact_pose", extra=_atk_extra(r, "rush_impact", "rush_impact_pose"))


def twin_pounce(pz):
    """Phase Two: one pounce, a landing beyond the player, a VISIBLE pivot, then a second pounce with
    its own compression tell. Recovery after the sequence is long (1.35 s) and highly punishable."""
    r = row("twin_pounce")
    T, tell = r["ticks"], r["tellTick"]
    (a0, a1), (b0, b1) = r["contactWindows"]
    st = stance()
    leg = r["travel"] * 0.5
    _c1, beats1, landed1 = _pounce_beats(st, tell, a0, a1, leg)
    pivot_at = a1 + 14
    tell2 = b0 - 33
    _c2, beats2, landed2 = _pounce_beats(st, tell2, b0, b1, leg, start_frame=pivot_at)
    pivot = merge(st, root=(0, -leg, st["root"][2] - 0.12), yaw=150.0,
                  pelvis=(0, -14, 10), spine1=(-2, -16, 12), spine2=(-2, -18, 12), chest=(2, -20, 10),
                  neck1=(10, -26, 6), neck2=(7, -20, 4), head=(-6, -16, 0), jaw=(10, 0, 0), ear_l=(-16, 0, 0),
                  tail1=(0, 26, 0), tail2=(2, 32, 0), tail3=(0, 26, 0),
                  fore_l=(paw_at("fore", "L", fwd=0.18, out=0.16, lift=0.12), -12, -24),
                  fore_r=(paw_at("fore", "R", fwd=-0.10, out=0.04), 6, -24),
                  hind_l=(paw_at("hind", "L", fwd=-0.14, out=0.10), 6, -20),
                  hind_r=(paw_at("hind", "R", fwd=0.10, out=0.02, lift=0.10), -6, -20))
    beats2 = [(f, merge(pose, root=(pose["root"][0], pose["root"][1] - leg, pose["root"][2]), yaw=150.0), i, e)
              for f, pose, i, e in beats2]
    landed2 = merge(landed2, root=(landed2["root"][0], landed2["root"][1] - leg, landed2["root"][2]), yaw=150.0)
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [(0, st, "BEZIER", "EASE_IN")] + beats1 + [(pivot_at, pivot, "BEZIER", "EASE_IN_OUT")] + beats2 + [
        (b1 + 18, merge(landed2, root=(0, -r["travel"], st["root"][2] - 0.14), chest=(12, 0, 0),
                        neck1=(18, 0, 0), head=(-4, 0, 0), jaw=(6, 0, 0)), "BEZIER", "EASE_IN_OUT"),
        (T - 26, merge(st, yaw=150.0, root=(0, -r["travel"], st["root"][2] - 0.06), chest=(4, 0, 0),
                       neck1=(10, 0, 0)), "BEZIER", "AUTO"),
        (T, merge(st, yaw=150.0, root=(0, -r["travel"], st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="idle", entry_pose="stance",
                  extra=dict(_atk_extra(r, "idle", "stance"), secondTellTick=tell2, pivotTick=pivot_at,
                             secondLaunchLockTick=int(round(b0 - 0.15 * 60))))


def chain_reversal(pz):
    """Phase Two: the Dragging Circle reverses once, after the chain catches on the collar fragment.
    Frame 0 is `circle_run` - the pose the circle is already running in (D-021). No instant swap: a
    metallic snag, a full-body check, THEN the reversal."""
    r = row("chain_reversal")
    T = r["ticks"]
    c0, c1 = r["contactWindows"][0]
    st = stance()
    run = circle_run_pose()
    snag = merge(run, root=(0, 0.10, run["root"][2] - 0.10),
                 pelvis=(-6, 10, -12), spine1=(-4, 12, -14), spine2=(-2, 14, -14), chest=(4, 16, -12),
                 neck1=(12, 20, -6), neck2=(8, 16, -4), head=(-2, 12, 0), jaw=(18, 0, 0), ear_l=(-20, 0, 0),
                 tail1=(-8, -22, 0), tail2=(-10, -28, 0), tail3=(-8, -22, 0), collar=(14, 0, 10),
                 fore_l=(paw_at("fore", "L", fwd=-0.16, out=0.16), 10, 16),
                 fore_r=(paw_at("fore", "R", fwd=-0.12, out=0.04), 10, 16),
                 hind_l=(paw_at("hind", "L", fwd=0.08, out=0.08), -6, 14),
                 hind_r=(paw_at("hind", "R", fwd=0.10), -6, 14))
    beats = [(0, run, "BEZIER", "EASE_OUT"), (10, snag, "BEZIER", "AUTO"), (c0, snag, "LINEAR", "AUTO")]
    n = 6
    for i in range(1, n + 1):
        u = i / float(n)
        f = int(round(lerp(c0, c1, u)))
        sw = math.sin(2 * math.pi * u * 2.0)
        beats.append((f, merge(run, yaw=-140.0 * ease(u),
                               root=(-r["side"] * ease(u), 0.0, run["root"][2] - 0.03 * abs(sw)),
                               pelvis=(0, 6, -10), spine1=(-2, 8, -12), spine2=(-2, 10, -12), chest=(0, 12, -10),
                               neck1=(6, 22, -6), neck2=(4, 18, -4), head=(-6, 14, 0),
                               tail1=(2, -20, 0), tail2=(4, -26, 0), tail3=(2, -20, 0),
                               fore_l=(paw_at("fore", "L", fwd=-0.28 * sw, out=0.10, lift=max(0.0, -0.16 * sw)), 4, 14),
                               fore_r=(paw_at("fore", "R", fwd=0.28 * sw, out=0.04, lift=max(0.0, 0.16 * sw)), -10, 14),
                               hind_l=(paw_at("hind", "L", fwd=0.24 * sw, out=0.06, lift=max(0.0, 0.14 * sw)), -8, 12),
                               hind_r=(paw_at("hind", "R", fwd=-0.24 * sw, lift=max(0.0, -0.14 * sw)), 6, 12)),
                      "LINEAR" if i < n else "BEZIER", "AUTO"))
    beats += [
        (int(lerp(c1, T, 0.50)), merge(st, yaw=-140.0, root=(-r["side"], 0, st["root"][2] - 0.05),
                                       chest=(-2, 6, -4), neck1=(6, 10, -2), head=(-5, 8, 0)), "BEZIER", "AUTO"),
        (T, merge(st, yaw=-140.0, root=(-r["side"], 0, st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ]
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, beats)
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="circle_run", entry_pose="circle_run_pose",
                  extra=dict(_atk_extra(r, "circle_run", "circle_run_pose"), snagTick=10, checkEndTick=c0))


def first_toll_frenzy(pz):
    """Low-health culmination: rake, opposite rake, delayed bite, a 2.5 m backward retreat, then a
    long recovery. Authored, finite, and highly punishable at the end (spec s16.7)."""
    r = row("first_toll_frenzy")
    T = r["ticks"]
    (a0, a1), (b0, b1), (c0, c1) = r["contactWindows"]
    st = stance()
    _u1, rake1 = _rake_beats(st, r["tellTick"], a0, a1, mirror=1.0, lunge=0.26, side=0.16)
    _u2, rake2 = _rake_beats(st, b0 - 8, b0, b1, mirror=-1.0, lunge=0.24, side=0.16)
    rake2 = [(f, merge(p, root=(p["root"][0] + 0.16, p["root"][1] - 0.26, p["root"][2])), i, e)
             for f, p, i, e in rake2]
    base2 = (0.0, -0.50)
    cock = merge(st, root=(base2[0], base2[1], st["root"][2] - 0.05),
                 chest=(-8, 0, 0), neck1=(-10, 0, 0), neck2=(-8, 0, 0), head=(5, 0, 0), jaw=(-4, 0, 0),
                 ear_l=(-20, 0, 0), collar=(8, 0, 0))
    retreat_y = base2[1] - r["travel"]
    pz.begin(MC.clip_name(r["clip"]), T, False)
    write(pz, [(0, st, "BEZIER", "EASE_IN")] + rake1 + rake2 + [
        (b1 + 10, cock, "BEZIER", "EASE_IN_OUT"),
        (c0 - 6, cock, "LINEAR", "AUTO"),
        (c0, merge(cock, root=(base2[0], base2[1] - 0.14, st["root"][2] - 0.07), neck1=(8, 0, 0),
                   neck2=(5, 0, 0), head=(-4, 0, 0), jaw=(34, 0, 0), chest=(3, 0, 0)), "LINEAR", "AUTO"),
        (c1, merge(st, root=(base2[0], base2[1] - 0.28, st["root"][2] - 0.06), chest=(13, 0, 0),
                   neck1=(19, 0, 0), neck2=(12, 0, 0), head=(-6, 0, 0), jaw=(0, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=0.20), -8, 0), fore_r=(paw_at("fore", "R", fwd=0.20), -8, 0)),
         "BEZIER", "EASE_OUT"),
        (c1 + 18, merge(st, root=(base2[0], retreat_y * 0.45, st["root"][2] - 0.10),
                        pelvis=(8, 0, 0), chest=(-10, 0, 0), neck1=(-8, 0, 0), head=(4, 0, 0), jaw=(10, 0, 0),
                        ear_l=(-14, 0, 0),
                        fore_l=(paw_at("fore", "L", fwd=-0.30, lift=0.16), 12, 0),
                        fore_r=(paw_at("fore", "R", fwd=-0.26, lift=0.14), 12, 0),
                        hind_l=(paw_at("hind", "L", fwd=-0.20), 6, 0), hind_r=(paw_at("hind", "R", fwd=-0.24), 6, 0)),
         "BEZIER", "AUTO"),
        (c1 + 38, merge(st, root=(base2[0], retreat_y, st["root"][2] - 0.14), pelvis=(6, 0, 0),
                        chest=(-6, 0, 0), neck1=(-4, 0, 0), head=(2, 0, 0), jaw=(16, 0, 0), ear_l=(-6, 0, 0),
                        fore_l=(paw_at("fore", "L", fwd=-0.10), 4, 0), fore_r=(paw_at("fore", "R", fwd=-0.12), 4, 0)),
         "BEZIER", "EASE_OUT"),
        (T - 40, merge(st, root=(base2[0], retreat_y, st["root"][2] - 0.16), chest=(4, 0, 0),
                       neck1=(12, 0, 0), head=(-2, 0, 0), jaw=(20, 0, 0), ear_l=(-4, 0, 0),
                       collar=(6, 0, 0)), "BEZIER", "AUTO"),
        (T - 14, merge(st, root=(base2[0], retreat_y, st["root"][2] - 0.08), chest=(2, 0, 0),
                       neck1=(9, 0, 0), jaw=(8, 0, 0)), "BEZIER", "AUTO"),
        (T, merge(st, root=(base2[0], retreat_y, st["root"][2])), "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(contacts=r["contactWindows"], policy="xz", attack=r, kind="attack",
                  entry="idle", entry_pose="stance",
                  extra=dict(_atk_extra(r, "idle", "stance"), authored=True, cancellable=False,
                             retreatMetres=abs(r["travel"])))


# ---- reactions, Break, flow -----------------------------------------------------------------------

def hurt_clip(pz, clip, yaw_deg, heavy=False):
    T = body_ticks(clip)
    st = stance()
    s = 1.0 if yaw_deg >= 0 else -1.0
    flinch = merge(st, root=(0.04 * s, 0.05 if heavy else 0.03, st["root"][2] - (0.14 if heavy else 0.05)),
                   pelvis=(4, yaw_deg * 0.20, -6 * s), spine1=(3, yaw_deg * 0.26, -8 * s),
                   spine2=(2, yaw_deg * 0.30, -9 * s), chest=(-8 if heavy else -4, yaw_deg * 0.34, -10 * s),
                   neck1=(-14 if heavy else -8, yaw_deg * 0.40, -6 * s), neck2=(-10, yaw_deg * 0.34, -4 * s),
                   head=(6, yaw_deg * 0.30, 0), jaw=(20 if heavy else 12, 0, 0), ear_l=(-24, 0, 0),
                   tail1=(-8, -yaw_deg * 0.3, 0), tail2=(-10, -yaw_deg * 0.4, 0), tail3=(-8, -yaw_deg * 0.3, 0),
                   collar=(10, 0, -8 * s),
                   fore_l=(paw_at("fore", "L", fwd=-0.10 if heavy else -0.05, out=0.08 * s), 6, 0),
                   fore_r=(paw_at("fore", "R", fwd=-0.10 if heavy else -0.05, out=0.08 * s), 6, 0))
    beats = [(0, st, "BEZIER", "EASE_OUT"), (max(2, int(T * 0.28)), flinch, "BEZIER", "EASE_OUT")]
    if heavy:
        beats.append((int(T * 0.58), merge(flinch, root=(0.02 * s, -0.10, st["root"][2] - 0.06),
                                           chest=(4, yaw_deg * 0.16, -4 * s), neck1=(6, yaw_deg * 0.2, -2 * s),
                                           head=(-2, yaw_deg * 0.14, 0), jaw=(8, 0, 0),
                                           fore_l=(paw_at("fore", "L", fwd=0.14), -8, 0),
                                           fore_r=(paw_at("fore", "R", fwd=0.10), -8, 0)), "BEZIER", "AUTO"))
    beats.append((T, st, "BEZIER", "EASE_IN_OUT"))
    pz.begin(MC.clip_name(clip), T, False)
    write(pz, beats)
    return pz.end(policy="none", kind="hurt", entry="idle", entry_pose="stance")


def break_enter(pz):
    """Forelegs buckle, the collar slams the floor, the body ends SIDEWAYS to the player. The last
    frame is `break_down` - which is frame 0 of break_loop and break_recover (D-021)."""
    T = body_ticks("break_enter")
    st = stance()
    down = break_down_pose()
    pz.begin(MC.clip_name("break_enter"), T, False)
    write(pz, [
        (0, st, "BEZIER", "EASE_IN"),
        (int(T * 0.26), merge(st, root=(0, 0.04, st["root"][2] - 0.20), pelvis=(-6, 0, -4), chest=(12, 0, -8),
                              neck1=(18, -4, -6), head=(-2, -4, 0), jaw=(16, 0, 0), ear_l=(-22, 0, 0),
                              fore_l=(paw_at("fore", "L", fwd=0.16, out=0.10), -14, 6),
                              fore_r=(paw_at("fore", "R", fwd=0.12, out=0.02), -14, 6)), "BEZIER", "EASE_IN"),
        (int(T * 0.62), merge(down, root=(0, 0.08, down["root"][2] + 0.14), yaw=14.0,
                              chest=(16, 0, -22), neck1=(28, -8, -20), head=(2, -8, -10)), "BEZIER", "EASE_OUT"),
        (T, down, "BEZIER", "EASE_OUT"),
    ])
    return pz.end(policy="none", kind="break", entry="idle", entry_pose="stance",
                  extra={"exitPose": "break_down"})


def break_loop(pz):
    """Downed, ringing. Loops to fill the 2.4 s punish window (spec s16.8)."""
    T = body_ticks("break_loop")
    down = break_down_pose()
    pz.begin(MC.clip_name("break_loop", True), T, True)
    beats = []
    for i in range(5):
        t = i / 4.0
        a = math.sin(2 * math.pi * t)
        beats.append((int(round(t * T)), merge(down,
                                               root=(down["root"][0], down["root"][1], down["root"][2] + 0.020 * a),
                                               chest=(14 + 3 * a, 0, -34), neck1=(26 + 4 * a, -10, -30),
                                               head=(4 - 3 * a, -12, -16), jaw=(22 + 6 * a, 0, 0),
                                               ear_l=(-26 + 4 * a, 0, 0), collar=(-24 + 5 * a, 0, -20)),
                      "SINE", "EASE_IN_OUT"))
    write(pz, beats)
    return pz.end(policy="none", kind="break", entry="break_down", entry_pose="break_down_pose")


def break_recover(pz):
    """Pushes back up where it fell - no teleport (spec s16.8)."""
    T = body_ticks("break_recover")
    st = stance()
    down = break_down_pose()
    pz.begin(MC.clip_name("break_recover"), T, False)
    write(pz, [
        (0, down, "BEZIER", "EASE_IN"),
        (int(T * 0.42), merge(st, root=(0, 0.06, st["root"][2] - 0.34), yaw=16.0,
                              pelvis=(-4, 0, -12), spine1=(-2, 0, -14), spine2=(2, 0, -16), chest=(10, 0, -18),
                              neck1=(18, -6, -16), neck2=(12, -8, -12), head=(0, -6, -8), jaw=(14, 0, 0),
                              collar=(-12, 0, -10),
                              fore_l=(paw_at("fore", "L", fwd=0.24, out=0.16), -20, 12),
                              fore_r=(paw_at("fore", "R", fwd=0.18, out=0.0), -20, 12),
                              hind_l=(paw_at("hind", "L", out=0.12), -6, 14),
                              hind_r=(paw_at("hind", "R"), -6, 14)), "BEZIER", "AUTO"),
        (int(T * 0.76), merge(st, root=(0, 0.02, st["root"][2] - 0.12), yaw=8.0, chest=(4, 0, -6),
                              neck1=(10, -2, -4), head=(-4, -2, 0), jaw=(6, 0, 0)), "BEZIER", "AUTO"),
        (T, st, "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(policy="none", kind="break", entry="break_down", entry_pose="break_down_pose")


def phase_transition(pz):
    """The Collar Breaks (spec s16.6). 5.40 s: rear back, swing the collar up, STRIKE the silent bell,
    both crack, a full-body shudder, amber spills through the fracture, then settle. The last frame is
    `p2_settle`, which is frame 0 of the Phase Two idle (D-021)."""
    T = body_ticks("phase_transition")
    st = stance()
    settle = p2_settle_pose()
    pz.begin(MC.clip_name("phase_transition"), T, False)
    write(pz, [
        (0, st, "BEZIER", "EASE_IN"),
        (40, merge(st, root=(0, 0.10, st["root"][2] + 0.04), chest=(-14, 0, 0), neck1=(-22, 0, 0),
                   neck2=(-16, 0, 0), head=(10, 0, 0), jaw=(14, 0, 0), ear_l=(-30, 0, 0), collar=(18, 0, 0),
                   fore_l=(paw_at("fore", "L", fwd=-0.10, out=0.12), 6, 0),
                   fore_r=(paw_at("fore", "R", fwd=-0.10, out=0.12), 6, 0)), "BEZIER", "AUTO"),
        (96, merge(st, root=(0, 0.14, st["root"][2] + 0.06), chest=(-20, 0, 8), neck1=(-30, 6, 6),
                   neck2=(-22, 5, 4), head=(14, 4, 0), jaw=(8, 0, 0), collar=(26, 0, 10),
                   tail1=(-14, 0, 0), tail2=(-18, 0, 0), tail3=(-14, 0, 0)), "BEZIER", "EASE_IN"),
        (120, merge(st, root=(0, -0.06, st["root"][2] - 0.10), chest=(22, 0, -6), neck1=(30, -4, -4),
                    neck2=(22, -3, -2), head=(-8, -2, 0), jaw=(26, 0, 0), collar=(-30, 0, -8)),
         "LINEAR", "AUTO"),
        (132, merge(st, root=(0, -0.02, st["root"][2] - 0.22), chest=(26, 0, 10), neck1=(20, 8, 12),
                    neck2=(14, 6, 8), head=(-12, 4, 0), jaw=(34, 0, 0), ear_l=(-30, 0, 0), collar=(-14, 0, 14),
                    fore_l=(paw_at("fore", "L", fwd=0.10, out=0.16), -8, 0),
                    fore_r=(paw_at("fore", "R", fwd=0.08, out=0.16), -8, 0)), "BEZIER", "EASE_OUT"),
        (168, merge(st, root=(0, 0.04, st["root"][2] - 0.30), chest=(10, -6, -12), neck1=(24, -10, -10),
                    neck2=(16, -8, -6), head=(-4, -6, 0), jaw=(20, 0, 0), ear_l=(-22, 0, 0), collar=(6, 0, -12)),
         "BEZIER", "AUTO"),
        (220, merge(st, root=(0, 0.02, st["root"][2] - 0.18), chest=(2, 8, 10), neck1=(12, 12, 8),
                    head=(-6, 8, 0), jaw=(10, 0, 0), ear_l=(-10, 0, 0), collar=(-8, 0, 10),
                    tail1=(0, -14, 0), tail2=(2, -18, 0), tail3=(0, -14, 0)), "BEZIER", "AUTO"),
        (274, merge(settle, root=(0, 0.0, settle["root"][2] - 0.06), chest=(6, -4, -6), neck1=(18, -6, -4),
                    head=(-6, -4, 0), jaw=(12, 0, 0)), "BEZIER", "AUTO"),
        (T, settle, "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(policy="none", kind="flow", entry="idle", entry_pose="stance",
                  extra={"exitPose": "p2_settle", "firstViewSeconds": round(T / 60.0, 2),
                         "skippableAfterSeconds": 2.0,
                         "note": "spec s15.8 2-7 s and s16.6 first view under six seconds"})


def dormant_loop(pz):
    """The Dormant state: the hound folded under the bell arch, only the slow bell-breath moving."""
    T = body_ticks("dormant_loop")
    base = dormant_pose()
    pz.begin(MC.clip_name("dormant_loop", True), T, True)
    beats = []
    for i in range(5):
        t = i / 4.0
        a = math.sin(2 * math.pi * t)
        if i in (0, 4):
            beats.append((int(round(t * T)), base, "SINE", "EASE_IN_OUT"))
            continue
        beats.append((int(round(t * T)), merge(base, root=(0, 0.16, base["root"][2] - 0.014 * abs(a)),
                                               chest=(22 - 1.6 * a, 0, 0), neck1=(34 + 2 * a, 0, 0),
                                               head=(6 - 1.5 * a, 0, 0), ear_l=(-34 + 3 * a, 0, 0),
                                               collar=(-6 + 2 * a, 0, 0)), "SINE", "EASE_IN_OUT"))
    write(pz, beats)
    return pz.end(policy="none", kind="flow", entry="dormant", entry_pose="dormant_pose")


def intro(pz):
    """Rises out of the Dormant crouch and tolls the collar once. Frame 0 is `dormant` (D-021)."""
    T = body_ticks("intro")
    st = stance()
    dormant = dormant_pose()
    pz.begin(MC.clip_name("intro"), T, False)
    write(pz, [
        (0, dormant, "BEZIER", "EASE_IN"),
        (54, merge(dormant, neck1=(20, 0, 0), neck2=(16, 0, 0), head=(-2, 0, 0), jaw=(10, 0, 0),
                   ear_l=(-18, 0, 0)), "BEZIER", "AUTO"),
        (108, merge(st, root=(0, 0.08, st["root"][2] - 0.14), chest=(-8, 0, 0), neck1=(-6, 0, 0),
                    head=(2, 0, 0), jaw=(18, 0, 0), ear_l=(-8, 0, 0), collar=(10, 0, 0),
                    fore_l=(paw_at("fore", "L", fwd=0.04, out=0.06), -6, 0),
                    fore_r=(paw_at("fore", "R", fwd=0.02, out=0.06), -6, 0)), "BEZIER", "AUTO"),
        (146, merge(st, root=(0, 0.04, st["root"][2] + 0.03), chest=(-16, 0, 0), neck1=(-24, 0, 0),
                    neck2=(-18, 0, 0), head=(10, 0, 0), jaw=(6, 0, 0), collar=(22, 0, 0)), "BEZIER", "EASE_IN"),
        (164, merge(st, root=(0, 0.0, st["root"][2] - 0.20), chest=(22, 0, 0), neck1=(28, 0, 0),
                    neck2=(20, 0, 0), head=(-8, 0, 0), jaw=(30, 0, 0), collar=(-26, 0, 0)), "LINEAR", "AUTO"),
        (196, merge(st, root=(0, 0.02, st["root"][2] - 0.08), chest=(8, 0, 0), neck1=(14, 0, 0),
                    head=(-6, 0, 0), jaw=(14, 0, 0), collar=(-6, 0, 0), ear_l=(-14, 0, 0)), "BEZIER", "AUTO"),
        (T, st, "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(policy="none", kind="flow", entry="dormant", entry_pose="dormant_pose")


def victory_loop(pz):
    T = body_ticks("victory_loop")
    st = stance()
    over = merge(st, root=(0, -0.06, st["root"][2] - 0.08),
                 chest=(10, 0, 0), neck1=(20, 0, 0), neck2=(14, 0, 0), head=(-6, 0, 0), jaw=(6, 0, 0),
                 ear_l=(-10, 0, 0), tail1=(2, 0, 0), tail2=(3, 0, 0), tail3=(2, 0, 0),
                 fore_l=(paw_at("fore", "L", fwd=0.12, out=0.06), -4, 0),
                 fore_r=(paw_at("fore", "R", fwd=0.10, out=0.06), -4, 0))
    pz.begin(MC.clip_name("victory_loop", True), T, True)
    beats = []
    for i in range(5):
        t = i / 4.0
        a = math.sin(2 * math.pi * t)
        if i in (0, 4):
            beats.append((int(round(t * T)), over, "SINE", "EASE_IN_OUT"))
            continue
        beats.append((int(round(t * T)), merge(over, root=(0, -0.06, over["root"][2] - 0.018 * abs(a)),
                                               chest=(10 - 2 * a, 0, 0), neck1=(20 + 2.5 * a, 0, 0),
                                               head=(-6 - 2 * a, 1.5 * a, 0), jaw=(6 + 5 * abs(a), 0, 0),
                                               ear_l=(-10 - 4 * a, 3 * a, 0), collar=(2 * a, 0, 1.5 * a)),
                      "SINE", "EASE_IN_OUT"))
    write(pz, beats)
    return pz.end(policy="none", kind="flow", entry="blend", entry_pose="self loop seam")


def death(pz):
    """The toll stops. Forequarters collapse forward, the collar rolls, the chain goes slack. This is
    NOT a state anything boots into - see idle_loop's `isDefault`."""
    T = body_ticks("death")
    st = stance()
    pz.begin(MC.clip_name("death"), T, False)
    write(pz, [
        (0, st, "BEZIER", "EASE_IN"),
        (24, merge(st, root=(0, 0.06, st["root"][2] - 0.10), chest=(-12, 4, 6), neck1=(-18, 6, 4),
                   neck2=(-14, 5, 2), head=(8, 4, 0), jaw=(28, 0, 0), ear_l=(-26, 0, 0), collar=(14, 0, 6)),
         "BEZIER", "EASE_OUT"),
        (58, merge(st, root=(0, 0.02, st["root"][2] - 0.44), pelvis=(4, 0, -10), spine1=(4, 0, -12),
                   spine2=(6, 0, -14), chest=(20, -4, -18), neck1=(28, -8, -16), neck2=(20, -8, -12),
                   head=(2, -6, -6), jaw=(24, 0, 0), ear_l=(-16, 0, 0), collar=(-18, 0, -14),
                   fore_l=(paw_at("fore", "L", fwd=0.34, out=0.14, lift=-0.04), -28, 10),
                   fore_r=(paw_at("fore", "R", fwd=0.28, out=0.0, lift=-0.04), -28, 10),
                   hind_l=(paw_at("hind", "L", fwd=-0.06, out=0.10), 8, 12),
                   hind_r=(paw_at("hind", "R", fwd=-0.10), 8, 12)), "BEZIER", "AUTO"),
        (98, merge(st, root=(0, 0.10, st["root"][2] - 0.66), yaw=22.0, pelvis=(-2, 0, -26),
                   spine1=(0, 0, -30), spine2=(4, 0, -34), chest=(16, 0, -38), neck1=(30, -14, -32),
                   neck2=(22, -16, -24), head=(6, -14, -18), jaw=(16, 0, 0), ear_l=(-8, 0, 0),
                   tail1=(-2, 12, 0), tail2=(-4, 16, 0), tail3=(-2, 12, 0), collar=(-26, 0, -22),
                   fore_l=(paw_at("fore", "L", fwd=0.40, out=0.26, lift=-0.06), -34, 22),
                   fore_r=(paw_at("fore", "R", fwd=0.30, out=-0.02, lift=-0.06), -34, 22),
                   hind_l=(paw_at("hind", "L", fwd=0.02, out=0.22, lift=-0.05), -10, 24),
                   hind_r=(paw_at("hind", "R", fwd=-0.04, out=-0.04, lift=-0.05), -10, 24)), "BEZIER", "AUTO"),
        (130, merge(st, root=(0, 0.12, st["root"][2] - 0.70), yaw=26.0, pelvis=(-4, 0, -28),
                    spine1=(-2, 0, -32), spine2=(2, 0, -36), chest=(12, 0, -40), neck1=(34, -18, -34),
                    neck2=(26, -20, -26), head=(12, -18, -20), jaw=(6, 0, 0), ear_l=(-4, 0, 0),
                    collar=(-30, 0, -24),
                    fore_l=(paw_at("fore", "L", fwd=0.42, out=0.28, lift=-0.07), -36, 24),
                    fore_r=(paw_at("fore", "R", fwd=0.32, out=-0.02, lift=-0.07), -36, 24),
                    hind_l=(paw_at("hind", "L", fwd=0.02, out=0.24, lift=-0.06), -12, 26),
                    hind_r=(paw_at("hind", "R", fwd=-0.04, out=-0.04, lift=-0.06), -12, 26)), "BEZIER", "AUTO"),
        (T, merge(st, root=(0, 0.12, st["root"][2] - 0.72), yaw=26.0, pelvis=(-4, 0, -28),
                  spine1=(-2, 0, -32), spine2=(2, 0, -36), chest=(11, 0, -40), neck1=(35, -18, -34),
                  neck2=(27, -20, -26), head=(13, -18, -20), jaw=(3, 0, 0), ear_l=(-2, 0, 0),
                  collar=(-30, 0, -24),
                  fore_l=(paw_at("fore", "L", fwd=0.42, out=0.28, lift=-0.07), -36, 24),
                  fore_r=(paw_at("fore", "R", fwd=0.32, out=-0.02, lift=-0.07), -36, 24),
                  hind_l=(paw_at("hind", "L", fwd=0.02, out=0.24, lift=-0.06), -12, 26),
                  hind_r=(paw_at("hind", "R", fwd=-0.04, out=-0.04, lift=-0.06), -12, 26)), "BEZIER", "EASE_IN_OUT"),
    ])
    return pz.end(policy="none", kind="flow", entry="idle", entry_pose="stance",
                  extra={"terminal": True, "isDefault": False})


# ---- the whole set --------------------------------------------------------------------------------

def author_all(arm, log, wanted=None):
    """Author every clip in morrowfang_clips.inventory(). `wanted` restricts to a set of action names
    or clip tokens (look-dev). Returns the per-clip stats rows."""
    pz = Poser(arm)
    jobs = [
        ("dormant_loop", lambda: dormant_loop(pz)),
        ("idle_loop", lambda: idle_loop(pz)),
        ("idle_alert_loop", lambda: idle_alert_loop(pz)),
        ("idle_p2_loop", lambda: idle_p2_loop(pz)),
        ("walk_loop", lambda: loco_clip(pz, "walk_loop", "walk", MC.STRIDE["walk_loop"], bob=0.035)),
        ("trot_loop", lambda: loco_clip(pz, "trot_loop", "trot", MC.STRIDE["trot_loop"], bob=0.055, lean=2)),
        ("run_loop", lambda: loco_clip(pz, "run_loop", "gallop", MC.STRIDE["run_loop"], bob=0.085, lean=5)),
        ("strafe_l_loop", lambda: loco_clip(pz, "strafe_l_loop", "walk", 0.22,
                                            side_stride=MC.STRIDE["strafe_l_loop"], bob=0.03)),
        ("strafe_r_loop", lambda: loco_clip(pz, "strafe_r_loop", "walk", 0.22,
                                            side_stride=-MC.STRIDE["strafe_r_loop"], bob=0.03)),
        ("back_loop", lambda: loco_clip(pz, "back_loop", "walk", -MC.STRIDE["back_loop"], bob=0.03)),
        ("turn_l", lambda: turn_clip(pz, "turn_l", 90.0)),
        ("turn_r", lambda: turn_clip(pz, "turn_r", -90.0)),
        ("intro", lambda: intro(pz)),
        ("victory_loop", lambda: victory_loop(pz)),
        ("hurt_front", lambda: hurt_clip(pz, "hurt_front", 0.0)),
        ("hurt_left", lambda: hurt_clip(pz, "hurt_left", 34.0)),
        ("hurt_right", lambda: hurt_clip(pz, "hurt_right", -34.0)),
        ("hurt_heavy", lambda: hurt_clip(pz, "hurt_heavy", 12.0, heavy=True)),
        ("break_enter", lambda: break_enter(pz)),
        ("break_loop", lambda: break_loop(pz)),
        ("break_recover", lambda: break_recover(pz)),
        ("phase_transition", lambda: phase_transition(pz)),
        ("death", lambda: death(pz)),
        ("bell_jaw_snap", lambda: bell_jaw_snap(pz)),
        ("foreclaw_rake", lambda: foreclaw_rake(pz)),
        ("rake_bite_delay", lambda: rake_bite_delay(pz)),
        ("chain_pounce", lambda: chain_pounce(pz)),
        ("chain_pounce_miss", lambda: chain_pounce_miss(pz)),
        ("dragging_circle", lambda: dragging_circle(pz)),
        ("collar_toll", lambda: collar_toll(pz)),
        ("shoulder_rush", lambda: shoulder_rush(pz)),
        ("shoulder_rush_wall", lambda: shoulder_rush_wall(pz)),
        ("twin_pounce", lambda: twin_pounce(pz)),
        ("broken_toll", lambda: broken_toll(pz)),
        ("chain_reversal", lambda: chain_reversal(pz)),
        ("first_toll_frenzy", lambda: first_toll_frenzy(pz)),
    ]
    out = []
    for token, fn in jobs:
        if wanted is not None and token not in wanted and MC.clip_name(token) not in wanted \
                and MC.clip_name(token, True) not in wanted:
            continue
        stats = fn()
        out.append(stats)
        if log:
            log.info("clip %-34s ticks=%-4d %-11s entry=%-12s fcurves=%-4d contacts=%s"
                     % (stats["name"], stats["ticks"], stats["kind"], stats["entry"], stats["fcurves"],
                        stats["contacts"]))
    return out
