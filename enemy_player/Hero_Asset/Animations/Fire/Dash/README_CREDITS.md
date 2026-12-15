# Aset Animasi Dash — Sumber & Lisensi

## File
`Assets/enemy_player/Hero_Asset/Animations/Fire/Dash/Dash_Roll.fbx`
(klip di dalamnya: `Dodge_roll`, 1.43 detik, 30 fps)

## Asal
- Paket: **KinemIQ — Free Game Animations (CC0)**, rilis `v1.0`
  https://github.com/Kinemiq/free-game-animations
  (file `KinemIQ_Free_Animations_CC0_FBX.zip` → `FBX/Dodge_roll.fbx`)
- Motion aslinya dari **Universal Animation Library** karya **Quaternius** (CC0 1.0)
  https://quaternius.com

## Lisensi
**CC0 1.0 (public domain)** — bebas dipakai untuk proyek komersial, tanpa wajib kredit.
Kredit ke Quaternius & KinemIQ dihargai tapi tidak diwajibkan.

## Cara dipakai di project ini
1. FBX di-import dengan setting **Rig = Humanoid**, `Avatar Definition = Create From This Model`.
   (Rig KinemIQ beda nama bone dengan rig `Hero_Fire_Body`, jadi tidak bisa "Copy From Other Avatar".
   Unity me-retarget otomatis saat klip diputar di Animator milik hero.)
2. Klip dipasang di state **`Hero_Dash`** pada `fire_AnimatorController`.
3. State speed = `panjangKlip / 0.38s` (≈ 3.77x) supaya satu gerakan roll selesai tepat
   saat dash selesai (0.38 detik).
4. Root motion klip **dimatikan saat dash** (`Animator.applyRootMotion = false`) dan gerakan
   maju diatur oleh `HeroDash.cs`, jadi jarak dash selalu konsisten (`dashDistance`).
