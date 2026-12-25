using UnityEngine;

namespace DinoHunt.View
{
    /// <summary>A handful of small bits thrown up where a shot lands: grit from a wall, darker from a body. Only drawn.</summary>
    public sealed class BitsFx : MonoBehaviour
    {
        public static readonly Color Grit = new Color(0.36f, 0.33f, 0.28f), Blood = new Color(0.30f, 0.02f, 0.02f), Brass = new Color(0.72f, 0.52f, 0.20f);
        private const float Lasts = 0.55f, Gravity = 22f;

        private Transform[] _bits;
        private Vector3[] _speeds;
        private float _age, _size;

        public static void Spawn(Vector3 at, Vector3 towards, Color color, int count, float size, float speed)
        {
            var fx = new GameObject("Bits").AddComponent<BitsFx>();
            fx.transform.position = at;
            fx._size = size;
            fx._bits = new Transform[count];
            fx._speeds = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Transform bit = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                Destroy(bit.GetComponent<Collider>());
                bit.GetComponent<Renderer>().sharedMaterial = GreyboxMaterials.Get(color);
                bit.SetParent(fx.transform, false);
                bit.localRotation = Random.rotation;
                bit.localScale = Vector3.one * (size * Random.Range(0.5f, 1.2f));
                fx._bits[i] = bit;
                fx._speeds[i] = (towards + Random.insideUnitSphere * 0.8f) * (speed * Random.Range(0.4f, 1.1f));
            }
        }

        private void Update()
        {
            _age += Time.deltaTime;
            if (_age > Lasts) { Destroy(gameObject); return; }
            for (int i = 0; i < _bits.Length; i++)
            {
                _speeds[i] += Vector3.down * (Gravity * Time.deltaTime);
                _bits[i].position += _speeds[i] * Time.deltaTime;
                if (_age > Lasts * 0.6f) _bits[i].localScale = Vector3.one * (_size * (Lasts - _age) / (Lasts * 0.4f));
            }
        }
    }
}
