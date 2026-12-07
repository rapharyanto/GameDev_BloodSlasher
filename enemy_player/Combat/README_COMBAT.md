# Sistem Combat Hero vs Monster — Panduan Singkat

Semua script ada di `Assets/enemy_player/Combat/`.

## Alur serangan (dua arah)

| Arah | Script yang bekerja | Animasi |
|---|---|---|
| Hero menebas monster | `HeroAttackHitbox.cs` (deteksi state `slash1..slash9`, OverlapSphere di depan hero) → `Health.TakeDamage` | monster main state `GetHit` (diatur `EnemyAI.OnDamaged`) |
| Monster memukul hero | `EnemyAI.cs` (coroutine attack, cek OverlapSphere area pukulan) → `Health.TakeDamage` | hero main state `Hero_Hit` (diatur `HeroHitReaction.OnDamaged`) |

`Health.cs` menyimpan HP, i-frame (`invulnerabilityDuration`), event `Damaged` / `Died`,
dan `GrantInvulnerability()` (dipakai saat dash).

## Aim Assist (`HeroAutoAim.cs`)

- Radius deteksi = **SphereCollider (isTrigger)** di hero — default **radius 2.6 m**,
  center `(0, 0.9, 0)` (setinggi badan).
- Aktif **hanya saat hero menyerang** (nilai Animator `IsAttack` berubah > 0 / klik kiri).
- Memilih monster **terdekat** yang berada di dalam radius, lalu memutar hero menghadap monster itu
  (`instantSnap = true` → langsung snap).
- Arah hadap dikunci `holdDuration` detik supaya tidak dibalik root motion saat menebas.
- Kalau tidak ada monster di dalam radius → tebasan tetap lurus ke arah hero menghadap.

## HUD (`HeroHUD.cs`)

Ada di `Canvas > HeroHUD > healthBar_Red` (merah) dan `healthBar_Blue` (biru).

- **Bar merah** = HP hero. Turun halus (`healthChangeSpeed`) + kedip putih saat kena hit.
- **Bar biru** = cooldown dash. Penuh = siap dipakai; kosong = baru dipakai.

## Dash (`HeroDash.cs`)

- Tombol: **Left Shift** (keyboard) / **Right Shoulder** (gamepad).
  Aksi `Dash` ada di `Assets/InputSystem_Actions.inputactions` (map `Player`).
- `dashDistance = 4.5 m`, `dashDuration = 0.38 s`, `cooldown = 1.5 s` — semua bisa diubah di Inspector.
- Animasi: trigger `Dash` → state `Hero_Dash` (klip `Dash_Roll`, CC0).
- Selama dash: kontrol `MID_Player` dimatikan sementara, root motion animasi dimatikan
  (gerak diatur script, jadi jarak selalu konsisten), hero dapat i-frame, dan trail api menyala.
- Arah dash mengikuti input WASD (relatif kamera); kalau diam → ke arah hadap hero.

## Percikan darah (`BloodSplatter.cs` + `BloodHitEffect.cs`)

- `BloodHitEffect` dipasang di **hero dan monster** (termasuk prefab enemy).
  Tiap `Health.Damaged`, dia spawn prefab `Combat/VFX/BloodSplatter.prefab` di `DamageInfo.hitPoint`,
  menyembur mengikuti arah pukulan. Ukuran percikan ikut besar damage.
- Prefab-nya berisi 2 ParticleSystem: `Droplets` (butiran bulat kena gravitasi) dan `Mist` (kabut halus).

## Setup ulang otomatis

Menu: **Tools > Enemy Player Combat > 2. Setup HUD + Dash + Blood FX**

Aman dijalankan berulang (idempotent): import FBX dash, bikin material/prefab darah,
patch animator hero (state `Hero_Dash` + trigger `Dash`), pasang komponen di scene, dan rapikan HUD.

## Alat validasi

`CombatValidator.cs` — tambahkan komponen ini ke GameObject apa pun saat Play Mode
(isi field `hero` & `enemy`) untuk menjalankan 6 skenario tes otomatis dan mencetak
`[VALIDATE] PASS/FAIL` di Console. Script ini **tidak** dipakai gameplay, aman dihapus.
