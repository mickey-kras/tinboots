using UnityEngine;

namespace Tinboots.Gameplay.Player
{
    /// <summary>
    /// Soft secondary motion for a chain of bones that no animation drives (the scout's scarf tail):
    /// each joint is a verlet particle pulled back toward its rest shape, so the chain lags behind
    /// movement, swings when the character stops or turns, and bounces on jumps and landings.
    /// Runs after the Animator, on a fixed sub-step so it behaves the same at any frame rate.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class SpringChain : MonoBehaviour
    {
        [SerializeField] string rootBone = "ScarfTail1";
        // Fabric with weight: the sculpted shape is blown back, so it only weakly holds that shape;
        // gravity makes it hang when standing, and air drag streams it back when the body moves.
        [SerializeField, Range(0f, 1f)] float stiffness = 0.012f;  // pull toward the sculpted shape per step
        [SerializeField, Range(0f, 1f)] float damping = 0.03f;     // internal energy loss per step
        [SerializeField, Range(0f, 1f)] float airDrag = 0.06f;     // share of world velocity the air takes per step
        [SerializeField] Vector3 gravity = new(0f, -9.8f, 0f);
        [SerializeField] float maxBend = 80f;                      // degrees each joint may leave its sculpted direction

        const float Step = 1f / 90f;
        Transform[] bones;
        Quaternion[] restLocal;
        float[] lengths;
        Vector3[] pos, prev;
        float tipLength, carry;
        Vector3 tipLocalDir;   // direction of the tip in the last bone's space

        void Awake()
        {
            var root = Find(transform, rootBone);
            if (root == null) { enabled = false; return; }
            int n = 1; for (var t = root; t.childCount > 0; t = t.GetChild(0)) n++;
            bones = new Transform[n]; restLocal = new Quaternion[n];
            var b = root; for (int i = 0; i < n; i++) { bones[i] = b; restLocal[i] = b.localRotation; if (b.childCount > 0) b = b.GetChild(0); }
            lengths = new float[n];
            for (int i = 0; i < n - 1; i++) lengths[i] = Vector3.Distance(bones[i].position, bones[i + 1].position);
            tipLength = n > 1 ? lengths[n - 2] : 0.05f;
            lengths[n - 1] = tipLength;
            var tipDir = n > 1 ? (bones[n - 1].position - bones[n - 2].position).normalized : bones[0].up;
            tipLocalDir = Quaternion.Inverse(bones[n - 1].rotation) * tipDir;
            pos = new Vector3[n + 1]; prev = new Vector3[n + 1];
            Targets(pos); System.Array.Copy(pos, prev, pos.Length);
        }

        // rest-shape particle positions: bone heads plus a tip continuing the last bone
        void Targets(Vector3[] into)
        {
            int n = bones.Length;
            for (int i = 0; i < n; i++) into[i] = bones[i].position;
            into[n] = Tip();
        }

        void LateUpdate()
        {
            int n = bones.Length;
            for (int i = 0; i < n; i++) bones[i].localRotation = restLocal[i];   // back to the rest shape the parent carries
            var target = new Vector3[n + 1];
            Targets(target);

            carry = Mathf.Min(carry + Time.deltaTime, Step * 6);
            while (carry >= Step)
            {
                carry -= Step;
                pos[0] = target[0];
                for (int i = 1; i <= n; i++)
                {
                    var v = (pos[i] - prev[i]) * (1f - damping - airDrag);
                    prev[i] = pos[i];
                    pos[i] += v + gravity * (Step * Step);
                    pos[i] += (target[i] - pos[i]) * stiffness;
                }
                for (int i = 1; i <= n; i++)                                    // keep lengths and limit the bend
                {
                    var restDir = (target[i] - target[i - 1]).normalized;
                    var dir = pos[i] - pos[i - 1];
                    if (dir.sqrMagnitude < 1e-8f) dir = restDir;
                    dir = Vector3.RotateTowards(restDir, dir.normalized, maxBend * Mathf.Deg2Rad, 0f);
                    pos[i] = pos[i - 1] + dir * lengths[i - 1];
                }
            }

            for (int i = 0; i < n; i++)                                        // aim each bone at the next particle
            {
                var from = (i + 1 < n ? bones[i + 1].position : Tip()) - bones[i].position;
                var to = pos[i + 1] - bones[i].position;
                if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f)
                    bones[i].rotation = Quaternion.FromToRotation(from, to) * bones[i].rotation;
            }
        }

        Vector3 Tip() => bones[^1].position + bones[^1].rotation * tipLocalDir * tipLength;

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = Find(c, name); if (r != null) return r; }
            return null;
        }
    }
}
