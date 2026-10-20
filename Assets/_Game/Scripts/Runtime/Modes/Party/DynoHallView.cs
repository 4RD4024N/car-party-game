using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Authored Map_Dyno environment. Its root is the floor's gameplay origin (unit scale, no rotation).
    /// Fixed-size workshop slices grow the hall with its stations. Never scale textured geometry.
    /// </summary>
    public class DynoHallView : MonoBehaviour
    {
        [Min(1f)] public float BayWidth = 4.6f;
        public DynoBayView[] Bays = System.Array.Empty<DynoBayView>();
        public Transform[] Dividers = System.Array.Empty<Transform>();
        public TextMesh QteLeft;
        public TextMesh QteRight;
        public TextMesh QteKeys;
        public Transform TimerFill;
        public Renderer TimerRenderer;
        public float TimerWidth = 7.8f;
        public Transform[] StructureSlices = System.Array.Empty<Transform>();
        public Transform[] RearColumns = System.Array.Empty<Transform>();
        public Transform[] FrontColumns = System.Array.Empty<Transform>();
        public Transform OfficeEnd;
        public Transform StorageEnd;
        public float EndWidth = 4f;
        public int PreviewCount = 4;
        public int ActiveCount { get; private set; }
        public float BuildingWidth => ActiveCount * BayWidth + EndWidth * 2f;
        public bool IsModular => StructureSlices.Length > 0;
        public Vector3 QteKeyPosition = new(0f, 6.2f, 7.1f);
        public Vector3 TimerPosition = new(0f, 5.58f, 7.1f);
        public ReflectionProbe WorkshopReflection;
        [Tooltip("Zero for the editable modular source; a positive value locks a baked scene's geometry.")]
        public int BakedPlayerCount;

        void Awake() => Configure(BakedPlayerCount>0?BakedPlayerCount:PreviewCount);

        [ContextMenu("Preview Player Count")]
        void Preview() => Configure(PreviewCount);

        public int Capacity => BakedPlayerCount>0?BakedPlayerCount:Bays.Length;

        public void Configure(int count)
        {
            if (Capacity == 0) return;
            count = BakedPlayerCount>0?BakedPlayerCount:Mathf.Clamp(count, 1, Capacity);
            ActiveCount = count;
            for (int i = 0; i < Bays.Length; i++)
            {
                var bay = Bays[i];
                bay.gameObject.SetActive(i < count);
                if (i >= count) continue;
                var position = bay.transform.localPosition;
                position.x = (i - (count - 1) * 0.5f) * BayWidth;
                bay.transform.localPosition = position;
            }
            for (int i = 0; i < Dividers.Length; i++)
            {
                Dividers[i].gameObject.SetActive(i <= count);
                var position = Dividers[i].localPosition;
                position.x = (i - count * 0.5f) * BayWidth;
                Dividers[i].localPosition = position;
            }
            ConfigureRow(StructureSlices, count, false);
            ConfigureRow(RearColumns, count, true);
            // A clear facade: only the two end columns, so they never hide a player's car.
            for (int i = 0; i < FrontColumns.Length; i++)
            {
                FrontColumns[i].gameObject.SetActive(i == 0 || i == count);
                SetX(FrontColumns[i], (i - count * .5f) * BayWidth);
            }
            if (OfficeEnd) SetX(OfficeEnd, -(count * BayWidth + EndWidth) * .5f);
            if (StorageEnd) SetX(StorageEnd, (count * BayWidth + EndWidth) * .5f);
            // The same metre-based projection as the Blender source, continuous across any layout.
            if (IsModular)
            {
                var block = new MaterialPropertyBlock();
                foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.GetPropertyBlock(block);
                    block.SetVector("_TextureOrigin", transform.position);
                    renderer.SetPropertyBlock(block);
                }
            }
            if(WorkshopReflection)
            {
                WorkshopReflection.size=new Vector3(BuildingWidth,10f,18f);
                if(Application.isPlaying && WorkshopReflection.mode==UnityEngine.Rendering.ReflectionProbeMode.Realtime) WorkshopReflection.RenderProbe();
            }
        }

        void ConfigureRow(Transform[] row, int count, bool boundary)
        {
            for (int i = 0; i < row.Length; i++)
            {
                row[i].gameObject.SetActive(boundary ? i <= count : i < count);
                SetX(row[i], (i - (boundary ? count : count - 1) * .5f) * BayWidth);
            }
        }

        static void SetX(Transform node, float x)
        {
            var p = node.localPosition;
            p.x = x;
            node.localPosition = p;
        }
    }
}
