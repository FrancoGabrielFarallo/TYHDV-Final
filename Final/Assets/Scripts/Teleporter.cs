using UnityEngine;

namespace MGS2Tanker
{
    /// <summary>
    /// Teletransporte en ambos sentidos entre dos puntos (escaleras, escotillas, puertas entre pisos).
    ///
    /// Estructura del prefab:
    ///   Teleporter            (este script)
    ///   ├── Target-1          Empty + BoxCollider (Is Trigger) = área 1 y punto de llegada 1
    ///   └── Target-2          Empty + BoxCollider (Is Trigger) = área 2 y punto de llegada 2
    ///
    /// Si entrás al área de Target-1 aparecés en Target-2, y al revés.
    /// Al llegar quedás dentro del área de destino, pero esa área no se activa hasta que salgas de ella
    /// (así no rebotás de un lado al otro).
    /// La detección es por posición (BoxVolume), igual que las Rooms: no hace falta Rigidbody ni capas.
    /// </summary>
    public class Teleporter : MonoBehaviour
    {
        public enum Direction { Both, OnlyOneToTwo, OnlyTwoToOne }

        [Tooltip("Si se dejan vacíos, se buscan los hijos llamados \"Target-1\" y \"Target-2\".")]
        public Transform target1;
        public Transform target2;

        public Direction direction = Direction.Both;

        [Tooltip("True: al llegar, el jugador mira hacia el forward (flecha azul) del Target de destino. False: conserva su rotación.")]
        public bool useTargetRotation = true;

        [Tooltip("Segundos de espera mínima entre dos teletransportes.")]
        public float cooldown = 0.3f;

        BoxCollider area1, area2;
        bool armed1 = true, armed2 = true;
        float cooldownTimer;

        void Awake()
        {
            if (!target1) target1 = transform.Find("Target-1");
            if (!target2) target2 = transform.Find("Target-2");

            if (!target1 || !target2)
            {
                Debug.LogError($"[{name}] Faltan los hijos \"Target-1\" y/o \"Target-2\".", this);
                enabled = false;
                return;
            }

            area1 = target1.GetComponent<BoxCollider>();
            area2 = target2.GetComponent<BoxCollider>();
            if (!area1 || !area2)
                Debug.LogWarning($"[{name}] Cada Target necesita un BoxCollider (Is Trigger) que defina su área.", this);
            if (area1) area1.isTrigger = true;
            if (area2) area2.isTrigger = true;
        }

        void Update()
        {
            if (PauseManager.IsPaused) return;

            var player = PlayerHealth.Current;
            if (!player || !player.IsAlive) return;

            if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;

            Vector3 p = player.transform.position + Vector3.up * 0.1f;   // pies del jugador
            bool in1 = area1 && BoxVolume.Contains(area1, p);
            bool in2 = area2 && BoxVolume.Contains(area2, p);

            // Re-armar cada área cuando el jugador sale de ella.
            if (!in1) armed1 = true;
            if (!in2) armed2 = true;

            if (cooldownTimer > 0f) return;

            if (in1 && armed1 && direction != Direction.OnlyTwoToOne)
                Teleport(player, target2, ref armed2);
            else if (in2 && armed2 && direction != Direction.OnlyOneToTwo)
                Teleport(player, target1, ref armed1);
        }

        void Teleport(PlayerHealth player, Transform destination, ref bool destinationArmed)
        {
            Quaternion rot = useTargetRotation
                ? Quaternion.Euler(0f, destination.eulerAngles.y, 0f)
                : player.transform.rotation;

            var controller = player.GetComponent<PlayerController>();
            if (controller) controller.TeleportTo(destination.position, rot);
            else player.transform.SetPositionAndRotation(destination.position, rot);

            // El rastro viejo ya no sirve para que los soldados lo sigan.
            var trail = player.GetComponent<PlayerTrail>();
            if (trail) trail.Clear();

            // La cámara salta al nuevo lugar en vez de "viajar".
            var cam = FindFirstObjectByType<MGSCameraController>();
            if (cam) cam.Snap();

            destinationArmed = false;   // no rebotar: hay que salir del área de destino primero
            cooldownTimer = cooldown;
            Debug.Log($"[{name}] Teletransporte a {destination.name} ({destination.position}).");
        }

        void OnDrawGizmos()
        {
            Transform t1 = target1 ? target1 : transform.Find("Target-1");
            Transform t2 = target2 ? target2 : transform.Find("Target-2");
            DrawArea(t1, new Color(0.2f, 0.9f, 1f));
            DrawArea(t2, new Color(1f, 0.5f, 0.9f));

            if (t1 && t2)
            {
                Gizmos.color = Color.white;
                Vector3 a = t1.position + Vector3.up * 0.5f;
                Vector3 b = t2.position + Vector3.up * 0.5f;
                Gizmos.DrawLine(a, b);
#if UNITY_EDITOR
                string arrow = direction == Direction.Both ? "↔" : direction == Direction.OnlyOneToTwo ? "1 → 2" : "2 → 1";
                UnityEditor.Handles.Label((a + b) * 0.5f, $"{name}  {arrow}");
#endif
            }
        }

        static void DrawArea(Transform t, Color c)
        {
            if (!t) return;
            var box = t.GetComponent<BoxCollider>();
            if (box)
            {
                Gizmos.matrix = t.localToWorldMatrix;
                Gizmos.color = new Color(c.r, c.g, c.b, 0.15f);
                Gizmos.DrawCube(box.center, box.size);
                Gizmos.color = c;
                Gizmos.DrawWireCube(box.center, box.size);
                Gizmos.matrix = Matrix4x4.identity;
            }
            // Flecha de hacia dónde mira el jugador al llegar
            Gizmos.color = c;
            Vector3 p = t.position + Vector3.up * 0.1f;
            Gizmos.DrawSphere(p, 0.15f);
            Gizmos.DrawLine(p, p + t.forward * 1f);
        }
    }
}
