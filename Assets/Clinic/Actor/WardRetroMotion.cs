using UnityEngine;

namespace Clinic
{
    // Cosmetic motion, applied after the action. Remove our last offsets before animation evaluation.
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class WardRetroMotion : MonoBehaviour
    {
        private Animator animator;
        private Transform head;
        private readonly Transform[] locks = new Transform[10];
        private readonly Transform[] eyes = new Transform[4];
        private readonly Quaternion[] previousLocks = new Quaternion[10];
        private readonly Vector3[] basePositions = new Vector3[4];
        private readonly Vector3[] baseScales = new Vector3[4];
        private Quaternion previousHead, originalHead;
        private System.Random rng;
        private Vector3 deflection;
        private float clock, time, look, lookTarget, nextLook;
        private bool added;
        private static readonly int[] FreeStates =
        {
            Animator.StringToHash("Travel"), Animator.StringToHash("FP_Travel"),
            Animator.StringToHash("Idle"), Animator.StringToHash("Walk"),
            Animator.StringToHash("Run"), Animator.StringToHash("Crouch"),
            Animator.StringToHash("CrouchWalk"), Animator.StringToHash("Wave"),
            Animator.StringToHash("FP_Idle"), Animator.StringToHash("FP_Walk"),
            Animator.StringToHash("FP_Run"), Animator.StringToHash("FP_Crouch"),
            Animator.StringToHash("FP_CrouchWalk"), Animator.StringToHash("FP_Wave")
        };

        private void OnEnable()
        {
            animator = GetComponent<Animator>();
            BindProps();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                string key = t.name;
                switch (key)
                {
                    case "Head": if (!t.GetComponent<Renderer>()) head = t; break;
                    case "Eyelid.L": eyes[0] = t; break;
                    case "Eyelid.R": eyes[1] = t; break;
                    case "Gaze.L": eyes[2] = t; break;
                    case "Gaze.R": eyes[3] = t; break;
                }
                if (key.StartsWith("Lock", System.StringComparison.Ordinal)
                    && int.TryParse(key.Substring(4), out int n) && n >= 0 && n < 10)
                    locks[n] = t;
            }
            if (!head || System.Array.Exists(eyes, eye => !eye)) { enabled = false; return; }
            previousHead = head.rotation;
            rng = new System.Random(GetHashCode() ^ System.Environment.TickCount);
            clock = -.8f - (float)rng.NextDouble();
            deflection = Vector3.zero;
        }

        // Use on the local camera copy only. The remote full body remains intact.
        public void SetFirstPerson(bool active)
        {
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                switch (r.name)
                {
                    case "Head": case "Hair": case "Expression": case "Jaw": case "Fold":
                        r.enabled = !active;
                        break;
                }
            }
        }

        // Wrap phase through toe-off. A run lands a twentieth of a cycle earlier.
        private static bool Gait(int hash, out float seconds, out float contact)
        {
            seconds = 31f / 30; contact = 0f;
            if (hash == Walk || hash == WalkFP || hash == Low || hash == LowFP) return true;
            if (hash != Run && hash != RunFP) return false;
            seconds = 21f / 30; contact = -.05f; return true;
        }

        static readonly int Walk = Animator.StringToHash("Walk"), Low = Animator.StringToHash("CrouchWalk"), Run = Animator.StringToHash("Run");
        static readonly int WalkFP = Animator.StringToHash("FP_Walk"), LowFP = Animator.StringToHash("FP_CrouchWalk"), RunFP = Animator.StringToHash("FP_Run");
        private readonly (string renderer, string bone)[] grips = {
            ("Instant","CameraProp"), ("Snapshot","Photo"), ("Scanner","Scanner"),
            ("Smoke","Cigarette"), ("Bottle","Bottle"), ("Fold","Mask"), ("Jaw","Jaw")
        };
        private (SkinnedMeshRenderer mesh, Transform joint)[] attachments;
        void BindProps()
        {
            var skins = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var joints = GetComponentsInChildren<Transform>(true);
            attachments = new (SkinnedMeshRenderer, Transform)[grips.Length];
            for (int i = 0; i < grips.Length; ++i)
            {
                var grip = grips[i];
                attachments[i] = (System.Array.Find(skins, m => m.name == grip.renderer),
                    System.Array.Find(joints, j => j.name == grip.bone && !j.GetComponent<Renderer>()));
            }
        }

        public bool PlayAction(string action, bool firstPerson, float blendSeconds = .18f)
        {
            if (!animator || !animator.isInitialized || animator.layerCount == 0) return false;
            var target = (firstPerson ? "FP_" : "") + action;
            int hash = Animator.StringToHash("Base Layer." + target);
            if (!animator.HasState(0, hash)) return false;
            SetFirstPerson(firstPerson);
            var from = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            float offset = 0;
            if (Gait(Animator.StringToHash(target), out float seconds, out float contact)
                && Gait(from.shortNameHash, out _, out float was))
                offset = Mathf.Repeat(from.normalizedTime - was + contact,1f)*seconds;
            if (action == "Crouch" && (from.shortNameHash == Low || from.shortNameHash == LowFP))
                offset = 43f/30f;
            animator.CrossFadeInFixedTime(hash, Mathf.Max(0f, blendSeconds), 0, offset);
            return true;
        }

        private void Update() => Restore();
        private void OnDisable() => Restore();

        private void Restore()
        {
            if (!added) return;
            added = false;
            if (!head) return;
            head.localRotation = originalHead;
            for (int i = 0; i < eyes.Length; i++)
            {
                eyes[i].localPosition = basePositions[i];
                eyes[i].localScale = baseScales[i];
            }
            for (int i = 0; i < locks.Length; i++)
                if (locks[i]) locks[i].localRotation = previousLocks[i];
        }

        private void LateUpdate()
        {
            if (!animator || !animator.isInitialized || !animator.isActiveAndEnabled || animator.layerCount == 0) return;
            foreach (var item in attachments)
                if (item.mesh && item.joint) item.mesh.forceRenderingOff = item.joint.localScale.x < .96f;
            int state = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            bool free = !animator.IsInTransition(0) && System.Array.IndexOf(FreeStates, state) >= 0;
            Step(Mathf.Min(Time.deltaTime,.06f), free);
        }

        private void Step(float dt, bool free)
        {
            if (dt <= 0f) return;
            time += dt;
            clock += dt;
            if (clock >= .18f)
                clock = rng.NextDouble() < .08 ? -.14f : -2.05f - 3.3f * (float)rng.NextDouble();
            if (time >= nextLook)
            {
                nextLook = time + .65f + 2f * (float)rng.NextDouble();
                lookTarget = (float)rng.NextDouble() * 2f - 1f;
            }
            look = Mathf.Lerp(look, lookTarget, 1f - Mathf.Exp(-21f * dt));
            originalHead = head.localRotation;
            if (free) head.localRotation *= Quaternion.Euler(.65f * Mathf.Sin(time*2.7f), look * 2f, .37f * Mathf.Sin(time*1.7f));
            float closure = Mathf.SmoothStep(0f,1f,clock < .065f ? clock/.065f : (.18f-clock)/.115f);
            for (int i = 0; i < eyes.Length; i++)
            {
                Transform eye = eyes[i];
                baseScales[i] = eye.localScale;
                basePositions[i] = eye.localPosition;
                if (!free) continue;
                // The lower edge travels down from the brow. No pupil scaling.
                var p = basePositions[i];
                if (i < 2)
                {
                    // Blend two overlapping closures with max, keeping the eyelid on the lash line.
                    const float lidOpenY = .130f;
                    p.y = Mathf.Min(p.y, lidOpenY - .0191f * closure);
                }
                else
                {
                    // Local x is mirrored by the FBX conversion. Stay on the socket plane.
                    float delta = look * .0024f;
                    float orig = p.x;
                    float restX = i == 2 ? -.0485f : .0485f;
                    p.x = Mathf.Clamp(orig + delta, restX - .0052f, restX + .0052f);
                    p.z += (p.x-orig) * (i == 2 ? .30f : -.30f);
                }
                eye.localPosition = p;
            }
            Quaternion relative = Quaternion.Inverse(head.rotation) * previousHead;
            previousHead = head.rotation;
            relative.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            Vector3 target = Mathf.Abs(angle)>35f ? Vector3.zero :
                Vector3.ClampMagnitude(axis * (angle * .032f / dt),4f);
            deflection = Vector3.Lerp(deflection,target,1f-Mathf.Exp(-16f*dt));
            for (int i=0; i<locks.Length; i++)
            {
                if (!locks[i]) continue;
                previousLocks[i] = locks[i].localRotation;
                locks[i].localRotation = Quaternion.Euler(deflection*(.56f + .12f*(i%4))) * previousLocks[i];
            }
            added = true;
        }
    }
}
