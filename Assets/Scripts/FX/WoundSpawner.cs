using UnityEngine;
using ZombieRagdoll.Damage;

namespace ZombieRagdoll.FX
{
    /// <summary>
    /// Спавнер ран: декаль сидит точно в точке контакта и ориентируется по нормали
    /// (Quaternion.LookRotation), частицы берутся из пула. Один инстанс на сцену.
    /// </summary>
    public class WoundSpawner : MonoBehaviour
    {
        [Tooltip("Пул ран; находится на этом же объекте, если не задан")]
        [SerializeField] private WoundPool pool;

        [Tooltip("Отступ декали по нормали против z-fighting с поверхностью")]
        [SerializeField] private float decalLift = 0.01f;

        public static WoundSpawner Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            if (pool == null) pool = GetComponent<WoundPool>();
            if (pool != null) pool.Prewarm();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static void Spawn(Vector3 point, Vector3 normal, DamageType type)
        {
            if (Instance == null || Instance.pool == null) return;

            Instance.pool.SpawnDecal(point, normal, Instance.decalLift);
            Instance.pool.PlayParticles(point, normal);
        }
    }
}
