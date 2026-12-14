# Сборка сцены и префаба зомби (Этап 1)

Пошаговая сборка с нуля. Сцена и префаб **не коммитятся** — собираются в редакторе по этому
документу и сохраняются локально. Все числа ниже — дефолты сериализованных полей кода,
менять их в инспекторе не нужно (тюнинг — отдельная работа, после приёмки этапа).

Целевая версия: **Unity 2022.3 LTS** (совместимо с Unity 6), рендер — **URP**.

---

## 0. Первый запуск проекта

1. Откройте проект в Unity 2022.3 LTS — он подтянет пакеты из `Packages/manifest.json`
   (URP 14.0.11) и сгенерирует `Library/`.
2. Создайте URP-ассет: `Assets/Create/Rendering/URP Asset (with Universal Renderer)` —
   сохраните как `Assets/Settings/UniversalRenderPipelineAsset.asset`.
   Он не коммитится: его YAML ссылается на GUID-скрипты пакета URP, которые недоступны
   без установки пакета, поэтому ассет воспроизводится этим шагом за минуту.
3. `Edit/Project Settings/Graphics` → **Scriptable Render Pipeline Settings** → укажите
   созданный ассет. Материалы после этого перестанут быть розовыми.
4. Проверьте `Edit/Project Settings/Tags and Layers`: слои **ZombieBody (6), Ground (7),
   Player (8), Projectile (9)** уже объявлены (`ProjectSettings/TagManager.asset`),
   матрица коллизий уже глушит **ZombieBody × ZombieBody**. Ничего править не нужно.

---

## 1. Сцена тёмного туманного поля

Создайте сцену `Assets/Scenes/ZombieField.unity`.

### Ground

1. GameObject → 3D Object → Plane, имя `Ground`, Scale **(20, 1, 20)** — плоскость 200×200 м.
2. Слой объекта: **Ground**.
3. Материал: `Assets/Materials/GroundDark.mat` — шейдер **URP/Lit**, Base Map **#1A1D21**,
   Smoothness 0, Metallic 0.

### Освещение

1. Directional Light (`Moon`): Rotation (40, 160, 0), Color **#9FB4CC**, Intensity **0.25**,
   Shadows: Soft.
2. 2–3 Point Light по полю (`FogLamp1..3`): Y = 2.5, Color **#6C7A8C**, Intensity **1.5**,
   Range **12**.
3. `Window/Rendering/Lighting/Environment`:
   - **Skybox Material**: создайте `Assets/Materials/DarkSky.mat` (шейдер **Skybox/Procedural**),
     Sun Size 0.02, Atmosphere Thickness 0.4, тёмные тона (Sky Top **#05070A**,
     Horizon **#020304**), Exposure **0.5**.
   - **Fog**: вкл. Mode — **Exponential Squared**, Density **0.05**, Color **#0B0F14**.
     Встроенного объёмного тумана в URP нет — экспоненциальный в квадрате плюс чёрный
     Skybox дают «объёмный вид» этого этапа.

### Камера и испытательный стенд

1. Main Camera: позиция **(2, 1.6, −3)**, смотрит на точку спавна **(0, 1, 0)**.
   Тег камеры — **MainCamera** (нужен `DebugHitSender`).
2. Пустой GameObject `WoundFX`:
   - компоненты **WoundSpawner** и **WoundPool** (дефолты пула: prewarmDecals = 32,
     prewarmParticles = 12, particleLifetime = 1.5; decalLift = 0.01 у спавнера);
   - дочерний выключенный объект `DecalTemplate`: Quad, Scale (0.08, 0.08, 1),
     материал `Assets/Materials/WoundDecal.mat` — шейдер **URP/Unlit**, Base Map **#3A0A0A**;
   - дочерний выключенный объект `ParticleTemplate`: ParticleSystem — Burst 12,
     Start Size 0.05–0.12, Start Lifetime 0.8, Start Speed 1.5, Gravity Modifier 0.5,
     Color **#5C1010**; материал по умолчанию (текстур по ТЗ нет).
3. Перетащите `DebugHitSender` из `Assets/Tests/PlayMode` на пустой объект `TestHarness`.

---

## 2. Префаб зомби: скелет из примитивов

Соберите иерархию в сцене, затем перетащите корень в `Assets/Prefabs/ZombieRagdoll.prefab`.

Корень — `Zombie_Root`: пустой GameObject, **без физики** (точка спавна
и контроль направления). На нём — **ZombieRig**. Физика живёт с `Pelvis` вниз.

### 2.1 Сегменты

Каждый сегмент: примитив с Collider + Rigidbody (движок PhysX по умолчанию) +
**ActiveRagdollJoint** + **BioDamageReceiver**. У всех сегментов Rotation (0, 0, 0),
слой **ZombieBody**. Rigidbody: Interpolate — **Interpolate**, остальное по умолчанию.

| Сегмент          | Примитив (Scale / Capsule)           | Позиция          | Mass, кг | BioDamageReceiver: Part / isVital |
|------------------|--------------------------------------|------------------|---------:|-----------------------------------|
| Pelvis           | Cube 0.30 × 0.20 × 0.18              | (0, 1.00, 0)     | 14       | Abdomen / false                   |
| Spine            | Cube 0.32 × 0.34 × 0.20              | (0, 1.27, 0)     | 18       | Spine / **true**                  |
| Neck             | Capsule r 0.06, height 0.14          | (0, 1.51, 0)     | 2        | Neck / **true**                   |
| Head             | Capsule r 0.11, height 0.30          | (0, 1.73, 0)     | 5        | Head / **true**                   |
| UpperArm L/R     | Capsule r 0.06, height 0.28          | (±0.24, 1.30, 0) | 3        | UpperArm / false                  |
| LowerArm L/R     | Capsule r 0.05, height 0.26          | (±0.24, 1.03, 0) | 2        | LowerArm / false                  |
| UpperLeg L/R     | Capsule r 0.08, height 0.40          | (±0.09, 0.80, 0) | 9        | UpperLeg / false                  |
| LowerLeg L/R     | Capsule r 0.06, height 0.40          | (±0.09, 0.30, 0) | 4        | LowerLeg / false                  |

Суммарная масса — **75 кг** (торс доминирует, падение и вставание читаются честно).
Иерархия: `Zombie_Root → Pelvis → Spine → {Neck → Head, UpperArm L/R → LowerArm L/R}` и
`Pelvis → UpperLeg L/R → LowerLeg L/R`.

### 2.2 ConfigurableJoint каждого сегмента

Компонент ConfigurableJoint на каждом сегменте (кроме Pelvis — у него нет сустава).
**Connected Body** — родительский сегмент. Motion: X/Y/Z — **Locked**;
Angular X/Y/Z — **Limited** по таблице. `enablePreprocessing` и `enableCollision`
оставьте как есть — `ActiveRagdollJoint` выключает их сам при старте.

| Сустав (сегмент-владелец) | Connected Body | Angular X Low/High | Angular Y | Angular Z |
|---------------------------|----------------|-------------------:|----------:|----------:|
| Spine   (Spine → Pelvis)  | Pelvis         | −20° / +20°        | 10°       | 20°       |
| Neck    (Neck → Spine)    | Spine          | −15° / +30°        | 15°       | 10°       |
| Head    (Head → Neck)     | Neck           | −30° / +30°        | 40°       | 30°       |
| UpperArm (→ Spine)        | Spine          | −90° / +90°        | 90°       | 20°       |
| LowerArm (→ UpperArm)     | UpperArm       | 0° / +140° (локоть)| 10°       | 0°        |
| UpperLeg (→ Pelvis)       | Pelvis         | −120° / +30° (бедро)| 15°      | 10°       |
| LowerLeg (→ UpperLeg)     | UpperLeg       | 0° / +150° (колено)| 5°        | 0°        |

Axis — (1, 0, 0) по умолчанию, Secondary Axis — (0, 1, 0). Лимиты живут в кадре сустава:
после выставления значений сверьтесь с зелёным гизмо пределов в Scene-виде —
если дуга не совпадает с ожидаемым направлением сгиба, поправьте знак Low/High по гизмо
(известная особенность кадра ConfigurableJoint, редакторная сверка занимает секунды).

### 2.3 ActiveRagdollJoint — дефолты (совпадают с кодом)

| Поле            | Значение | Комментарий                                   |
|-----------------|---------:|-----------------------------------------------|
| Use Slerp Drive | true     | шарнирным суставам (локоть/колено) — **false** |
| Base Spring     | 1200     |                                               |
| Base Damper     | 80       |                                               |
| Max Force       | 6000     |                                               |

Режим дравов инспекторским флагом: Slerp Drive — шея, голова, плечи, бёдра;
Angular XDrive + YZDrive — локти, колени (Use Slerp Drive = false).

### 2.4 BioDamageReceiver — управляемые суставы

| Часть                 | Controlled Joints (какие суставы слабеют от её урона) |
|-----------------------|-------------------------------------------------------|
| Pelvis (Abdomen)      | Joint UpperLeg L, Joint UpperLeg R                    |
| Spine                 | Joint Spine (собственный)                             |
| Neck                  | Joint Neck (собственный)                              |
| Head                  | Joint Head (собственный)                              |
| UpperArm L / R        | собственный сустав плеча                              |
| LowerArm L / R        | собственный локтевой сустав                           |
| UpperLeg L / R        | собственный тазобедренный сустав                      |
| LowerLeg L / R        | собственный коленный сустав                           |

Прочие поля: Part Health = **100**, Shock Impulse Threshold = **35**, Balance —
ссылка на баланс-контроллер (см. ниже).

### 2.5 RagdollBalanceController — на Pelvis

| Поле                | Значение                                              |
|---------------------|-------------------------------------------------------|
| Pelvis              | Rigidbody Pelvis                                      |
| Chest               | Rigidbody Spine                                       |
| Upright Torque      | 900                                                   |
| Upright Damping     | 120                                                   |
| Chest Assist        | 0.5                                                   |
| Fall Angle Deg      | 55                                                    |
| Ground Mask         | **Ground**                                            |
| Foot Probe Distance | 0.25                                                  |
| Foot Probe Interval | 0.1                                                   |
| Stand Up Delay Min/Max | 1.5 / 3                                            |
| Stand Up Duration   | 2                                                     |
| Recover Angle Deg   | 20                                                    |
| Fallen Leg Muscle   | 0.15                                                  |
| Pelvis Lift Force   | 350                                                   |
| Leg Joints          | UpperLeg L/R + LowerLeg L/R — 4 сустава               |

Foot Left / Foot Right: два пустых дочерних объекта `FootProbe_L/R` у низа голеней —
позиции **(±0.09, 0.10, 0)** в мировых координатах; перетащите их в поля Foot Left/Foot Right.

Shock Damping Boost (поле ZombieRig, на корне) = **1.4**.

### 2.6 Сохранение

Перетащите `Zombie_Root` в `Assets/Prefabs/` → префаб готов. В сцене оставьте инстанс
в позиции (0, 0, 0). Плей-тесты — в `Docs/SmokeTest.md`.
