using System;
using System.Collections;
using UnityEngine;
using ZombieRagdoll.Core;

namespace ZombieRagdoll.Ragdoll
{
    /// <summary>Состояние манекена; переходами управляют урон, таймер шока и физические пороги.</summary>
    public enum RagdollState
    {
        Standing,
        Shock,
        Fallen,
        GettingUp,
        Destroyed
    }

    /// <summary>
    /// «Гироскоп» зомби: удерживает равновесие PD-моментом, детектирует падение
    /// (наклон + потеря опоры ног) и проводит плавное вставание. Один на зомби, живёт
    /// на тазу или груди. Вся логика — корутины и физические пороги, без state-библиотек.
    /// </summary>
    public class RagdollBalanceController : MonoBehaviour
    {
        [Header("Тела")]
        [Tooltip("Таз — обязателен; компонент обычно висит на нём же")]
        [SerializeField] private Rigidbody pelvis;
        [Tooltip("Грудь — опциональна, подтягивается вспомогательным моментом")]
        [SerializeField] private Rigidbody chest;

        [Header("Гироскоп")]
        [SerializeField] private float uprightTorque = 900f;   // Н·м на рад ошибки
        [SerializeField] private float uprightDamping = 120f;
        [SerializeField, Range(0f, 1f)] private float chestAssist = 0.5f;

        [Header("Детекция падения")]
        [SerializeField] private float fallAngleDeg = 55f;
        [SerializeField] private LayerMask groundMask;          // слой Ground
        [SerializeField] private float footProbeDistance = 0.25f;
        [SerializeField] private float footProbeInterval = 0.1f;
        [Tooltip("Стопы для raycast-пробы опоры (пустые дочерние точки у низа голеней)")]
        [SerializeField] private Transform footLeft;
        [SerializeField] private Transform footRight;
        [Tooltip("Суставы ног, пружины которых глушатся при падении и восстанавливаются при вставании")]
        [SerializeField] private ActiveRagdollJoint[] legJoints = Array.Empty<ActiveRagdollJoint>();

        [Header("Вставание")]
        [SerializeField] private float standUpDelayMin = 1.5f;
        [SerializeField] private float standUpDelayMax = 3f;
        [SerializeField] private float standUpDuration = 2f;
        [SerializeField] private float recoverAngleDeg = 20f;
        [SerializeField] private float fallenLegMuscle = 0.15f;
        [SerializeField] private float pelvisLiftForce = 350f;

        /// <summary>Срабатывает на каждом переходе состояния; новое состояние — в State.</summary>
        public event Action StateChanged;

        public RagdollState State { get; private set; } = RagdollState.Standing;

        /// <summary>Живучесть задаётся реестром ZombieRig.</summary>
        public ZombieVitality Vitality { get; set; } = ZombieVitality.Alive;

        public bool IsFallen => State == RagdollState.Fallen;
        public bool InShock => State == RagdollState.Shock;

        private float gyroFactor = 1f;          // множитель гироскопа во время вставания
        private float footProbeTimer;
        private float cachedTiltAngle;
        private bool cachedGrounded = true;
        private Coroutine activeRoutine;

        private void Awake()
        {
            if (pelvis == null) pelvis = GetComponent<Rigidbody>();
        }

        private void OnEnable()
        {
            footProbeTimer = footProbeInterval;
        }

        private void OnDisable()
        {
            StopActiveRoutine();
        }

        /// <summary>Нервный шок: гироскоп глохнет на время, тело заваливается вяло
        /// (демпферы усиливает ZombieRig по событию StateChanged).</summary>
        public void ApplyShock(float duration)
        {
            if (State == RagdollState.Destroyed || State == RagdollState.Shock) return;

            StopActiveRoutine();
            SetState(RagdollState.Shock);
            activeRoutine = StartCoroutine(ShockRoutine(duration));
        }

        /// <summary>Терминальный перевод в Destroyed (витальная часть уничтожена).</summary>
        public void MarkDestroyed()
        {
            StopActiveRoutine();
            SetState(RagdollState.Destroyed);
        }

        private void FixedUpdate()
        {
            if (pelvis == null || State == RagdollState.Destroyed) return;

            // Проба опоры и угла — раз в footProbeInterval, не каждый физшаг.
            footProbeTimer -= Time.deltaTime;
            if (footProbeTimer <= 0f)
            {
                footProbeTimer = footProbeInterval;
                cachedTiltAngle = Vector3.Angle(pelvis.transform.up, Vector3.up);
                cachedGrounded = ProbeFeet();
            }

            switch (State)
            {
                case RagdollState.Standing:
                    ApplyUprightTorque(1f);
                    if (IsOffBalance()) EnterFallen();
                    break;
                case RagdollState.GettingUp:
                    ApplyUprightTorque(gyroFactor);
                    if (IsOffBalance()) CancelGetUp(); // снова упал
                    break;
                // Shock и Fallen: гироскоп off.
            }
        }

        private void ApplyUprightTorque(float factor)
        {
            ApplyUprightTorqueToBody(pelvis, factor);
            if (chest != null) ApplyUprightTorqueToBody(chest, factor * chestAssist);
        }

        private void ApplyUprightTorqueToBody(Rigidbody body, float factor)
        {
            // PD на вращение: пропорциональный член — по углу между up тела и мировой
            // вертикалью (ось — их векторное произведение), демпфирующий — по угловой скорости.
            Vector3 axis = Vector3.Cross(body.transform.up, Vector3.up);
            if (axis.sqrMagnitude > 1e-8f)
            {
                float angleRad = Mathf.Asin(Mathf.Clamp(axis.magnitude, 0f, 1f));
                body.AddTorque(axis.normalized * (angleRad * uprightTorque * factor));
            }

            body.AddTorque(-body.angularVelocity * (uprightDamping * factor));
        }

        private bool IsOffBalance()
        {
            return cachedTiltAngle > fallAngleDeg && !cachedGrounded;
        }

        private bool ProbeFeet()
        {
            return ProbeFoot(footLeft) || ProbeFoot(footRight);
        }

        private bool ProbeFoot(Transform foot)
        {
            // Нет ссылки на стопу — не считаем опору потерянной (порог падения остаётся по углу).
            if (foot == null) return true;
            return Physics.Raycast(foot.position, Vector3.down, footProbeDistance, groundMask,
                QueryTriggerInteraction.Ignore);
        }

        private void EnterFallen()
        {
            if (State == RagdollState.Destroyed) return;

            StopActiveRoutine();
            SetState(RagdollState.Fallen);

            // Ноги обмякли: честный ragdoll.
            foreach (ActiveRagdollJoint joint in legJoints)
            {
                if (joint != null) joint.SetMuscleStrength(fallenLegMuscle);
            }

            activeRoutine = StartCoroutine(RecoverAfterFallRoutine());
        }

        private void CancelGetUp()
        {
            StopActiveRoutine();
            gyroFactor = 0f;
            EnterFallen();
        }

        private IEnumerator RecoverAfterFallRoutine()
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(standUpDelayMin, standUpDelayMax));
            if (State != RagdollState.Fallen || Vitality == ZombieVitality.Destroyed) yield break;

            yield return StandUpRoutine();
        }

        private IEnumerator StandUpRoutine()
        {
            SetState(RagdollState.GettingUp);

            float elapsed = 0f;
            while (elapsed < standUpDuration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / standUpDuration);

                // Гироскоп ramp 0→100%, пружины ног 15→100%.
                gyroFactor = progress;
                float legMuscle = Mathf.Lerp(fallenLegMuscle, 1f, progress);
                foreach (ActiveRagdollJoint joint in legJoints)
                {
                    if (joint != null) joint.SetMuscleStrength(legMuscle);
                }

                // Таз выталкивается вверх-силой, пока ноги снова не начнут нести вес.
                pelvis.AddForce(Vector3.up * pelvisLiftForce);
                yield return new WaitForFixedUpdate();
            }

            gyroFactor = 1f;
            if (cachedTiltAngle < recoverAngleDeg) SetState(RagdollState.Standing);
            else EnterFallen();
        }

        private IEnumerator ShockRoutine(float duration)
        {
            yield return new WaitForSeconds(duration);
            if (State != RagdollState.Shock) yield break;

            if (IsOffBalance()) EnterFallen(); // обычно уже лежит
            else SetState(RagdollState.Standing);
        }

        private void SetState(RagdollState next)
        {
            if (State == next) return;
            State = next;
            StateChanged?.Invoke();
        }

        private void StopActiveRoutine()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
        }
    }
}
