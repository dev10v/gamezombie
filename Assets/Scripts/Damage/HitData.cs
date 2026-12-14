using UnityEngine;

namespace ZombieRagdoll.Damage
{
    /// <summary>Данные одного попадания — единый контракт для оружия и тестовых скриптов.</summary>
    public struct HitData
    {
        /// <summary>Точный контакт (RaycastHit.point / Collision.GetContact).</summary>
        public Vector3 Point;

        /// <summary>Нормаль удара (наружу от поверхности контакта).</summary>
        public Vector3 Direction;

        /// <summary>Импульс, Н·с.</summary>
        public float Force;

        /// <summary>Урон мышце части, 0..∞.</summary>
        public float Damage;

        public DamageType Type;
    }
}
