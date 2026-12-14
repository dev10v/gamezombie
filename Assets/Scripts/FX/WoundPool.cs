using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace ZombieRagdoll.FX
{
    /// <summary>
    /// Пул ран: декали-квады и ParticleSystem инстанцируются один раз при прогреве,
    /// дальше только переиспользование — никаких Instantiate в бою.
    /// </summary>
    public class WoundPool : MonoBehaviour
    {
        [Tooltip("Шаблон декали: Quad с URP-материалом, выключенный дочерний объект")]
        [SerializeField] private GameObject decalTemplate;

        [Tooltip("Шаблон частиц: GameObject с ParticleSystem, выключенный дочерний объект")]
        [SerializeField] private GameObject particleTemplate;

        [SerializeField] private int prewarmDecals = 32;
        [SerializeField] private int prewarmParticles = 12;
        [SerializeField] private float particleLifetime = 1.5f;

        private readonly Queue<GameObject> freeDecals = new Queue<GameObject>();
        private readonly Queue<GameObject> freeParticles = new Queue<GameObject>();
        private readonly Queue<GameObject> liveDecals = new Queue<GameObject>();

        private bool prewarmed;

        public void Prewarm()
        {
            if (prewarmed) return;
            prewarmed = true;

            for (int i = 0; i < prewarmDecals; i++) freeDecals.Enqueue(InstantiateTemplate(decalTemplate));
            for (int i = 0; i < prewarmParticles; i++) freeParticles.Enqueue(InstantiateTemplate(particleTemplate));
        }

        /// <summary>Декаль в точную точку контакта, лицевой стороной по нормали удара.
        /// Если пул исчерпан — переиспользуется самая старая живая декаль.</summary>
        public void SpawnDecal(Vector3 point, Vector3 normal, float lift)
        {
            GameObject decal = freeDecals.Count > 0 ? freeDecals.Dequeue() : ReuseOldestDecal();
            if (decal == null) return;

            decal.transform.SetPositionAndRotation(point + normal * lift, Quaternion.LookRotation(normal));
            decal.SetActive(true);
            liveDecals.Enqueue(decal);
        }

        public void PlayParticles(Vector3 point, Vector3 normal)
        {
            // Пул исчерпан за окно жизни частиц — эффект пропускается: раздать один
            // объект двум пользователям нельзя, а Instantiate в бою запрещён пулом.
            if (freeParticles.Count == 0) return;

            GameObject go = freeParticles.Dequeue();

            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(normal));
            go.SetActive(true);

            ParticleSystem particles = go.GetComponent<ParticleSystem>();
            if (particles != null) particles.Play();

            StartCoroutine(ReturnParticleAfter(go, particleLifetime));
        }

        private GameObject InstantiateTemplate(GameObject template)
        {
            if (template == null) return null;
            GameObject instance = Instantiate(template, transform);
            instance.SetActive(false);
            return instance;
        }

        private GameObject ReuseOldestDecal()
        {
            // Самая старая живая декаль уходит на переустановку в новую точку.
            return liveDecals.Count > 0 ? liveDecals.Dequeue() : null;
        }

        private IEnumerator ReturnParticleAfter(GameObject go, float delay)
        {
            yield return new WaitForSeconds(delay);

            ParticleSystem particles = go.GetComponent<ParticleSystem>();
            if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.SetActive(false);
            freeParticles.Enqueue(go);
        }
    }
}
