# 🎄 ARproject — Beware of the Grinch

Application mobile de **réalité augmentée** (Android) sur le thème de **Noël**, développée dans le cadre du **Master 2 MTI3D de l'ENSAM**.

Elle constitue **une étape de la chasse au trésor** organisée par toute la classe : les joueurs parcourent une salle réelle et y retrouvent quatre activités en AR, chacune ancrée à un endroit précis, pour contrer les plans du Grinch.

---

## Sommaire

1. [Résumé du projet](#1-résumé-du-projet)
2. [Technologies utilisées](#2-technologies-utilisées)
3. [Phase de calage et de recalage](#3-phase-de-calage-et-de-recalage)
4. [Phase de jeu](#4-phase-de-jeu)
5. [Installation et build](#5-installation-et-build)
6. [Organisation du dépôt](#6-organisation-du-dépôt)
7. [Auteurs](#7-auteurs)

---

## 1. Résumé du projet

Le Grinch menace Noël. Pour l'arrêter, le joueur se déplace dans la salle, téléphone en main : l'application retrouve toute seule des points précis de la pièce et y fait apparaître, au bon endroit, quatre mini-jeux en réalité augmentée.

| # | Activité | Principe |
|---|----------|----------|
| 1 | **Shoot le Grinch !** | Viser à l'écran et lancer des boules de neige sur les voleurs de cadeaux (voleurs rouges et doré) sans toucher les innocents. Objectifs : 5 cadeaux rouges + 1 en or, avec 3 cœurs de vie et 3 boules de neige de munitions. |
| 2 | **Lancer de cadeaux (hotte)** | Attraper un cadeau et le lancer d'un geste vers le sac du Père Noël. Il faut marquer 5 points pour gagner. |
| 3 | **Désamorçage de la bombe du Grinch** | Désamorcer une bombe à retardement : code à saisir sur un clavier, mini-jeu des fils à relier. Une erreur de code coûte du temps (−15 s). |
| 4 | **Clé (récompense)** | Se rapprocher du cadeau final au pied du sapin et le viser avec le téléphone : une fois la zone atteinte, une interface de détection (jauge circulaire) permet de l'ouvrir et d'obtenir la récompense. |

**Principe clé : le joueur ne place jamais rien.** Les points d'ancrage ont été posés à l'avance par les développeurs (phase de *calage*), puis ajustés dans Unity (phase de *recalage*). Le jeu les retrouve automatiquement grâce aux **Cloud Anchors** de Google, ce qui permet à n'importe quel téléphone de revoir les activités au même endroit physique.

---

## 2. Technologies utilisées

| Domaine | Technologie |
|---------|-------------|
| Moteur | **Unity 6** (6000.3.24f1) |
| Rendu | **Universal Render Pipeline (URP) 17.3**, API graphique **Vulkan** |
| Réalité augmentée | **AR Foundation 6.3.5** + **ARCore XR Plugin 6.3.5** |
| Ancres persistantes | **ARCore Extensions (v1.58.0-arf6)** : **Cloud Anchors**, authentification **sans clé** (*Keyless*) |
| Interactions | **XR Interaction Toolkit 3.3.2**, **Input System** (tactile) |
| Interface | **uGUI** + **TextMesh Pro** |
| Scan 3D de la salle | **Gaussian Splatting** (paquet `wu.yize.gsplat`), utilisé dans la scène principale |
| Plateforme cible | **Android** (API minimale 30, IL2CPP, arm64) |
| Langage | **C#** |
| Données | `ancres.json` (IDs des Cloud Anchors et poses), lu via `JsonUtility` |
| Outils | Unity Editor (outil de recalage sur mesure), `adb`, Git / GitHub |

> Le paquet ARKit est présent dans le projet mais l'application ne cible qu'Android.

---

## 3. Phase de calage et de recalage

Cette phase est réservée aux **développeurs** : elle prépare les quatre ancres une fois pour toutes. Les joueurs n'y passent jamais.

### 3.1 Calage (sur le téléphone)

Le calage consiste à **poser et héberger** les quatre ancres dans la salle réelle.

**Build dédié.** Dans la scène `PointAndShoot`, le composant `GameManager` propose deux cases :

| Calage Only Build | Auto Start Game | Résultat |
|:-:|:-:|---|
| ✅ coché | ⬜ décoché | **Build de calage** : trois boutons apparaissent (*Calage*, *Valider l'ancre*, *Annuler*) |
| ⬜ décoché | ✅ coché | **Build de jeu** (version livrée aux joueurs) |

**Déroulé, pour chacune des 4 activités dans l'ordre :**

1. Appuyer sur **Calage**, puis filmer l'environnement pour qu'ARCore détecte les plans et cartographie la pièce.
2. **Toucher le sol ou la table** à l'endroit où l'activité doit apparaître : une ancre locale d'aperçu est posée (on peut la déplacer en touchant ailleurs).
3. Appuyer sur **Valider l'ancre** :
   - l'application vérifie la **qualité de la zone** filmée (qualité de la carte de points ≥ « suffisante ») ; sinon elle demande de tourner autour de l'endroit ;
   - l'ancre est **hébergée chez Google** (Cloud Anchor, durée de vie jusqu'à 365 jours) ;
   - son **ID** et sa **pose** sont écrits immédiatement dans `ancres.json` sur le téléphone (`<persistentDataPath>/_json/ancres.json`).
4. **Annuler** retire l'aperçu en cours, ou, à défaut, la dernière ancre enregistrée.

> ⚠️ Les quatre ancres doivent être posées **dans la même session AR** : elles partagent ainsi le même repère, ce que le recalage exige. Pour une ancre difficile à retrouver, filmer la zone **de près et sous plusieurs angles** (surfaces texturées) aide plus que scanner la salle de loin.

### 3.2 Recalage (dans Unity)

Le recalage relie ces ancres réelles aux **points d'apparition (« spawns »)** des activités dans la scène Unity. Il se pilote depuis l'Inspector du composant **`AnchorRecalibration`** :

1. **Importer** — *« Importer depuis le téléphone (adb pull) »*, ou *« Importer un fichier ancres.json… »*. Les ancres apparaissent en gizmos dans la scène (sphères et axes, étiquetées).
2. **Recaler** — *« Recaler les ancres sur les spawns »*. Un ajustement rigide (rotation autour de Y + translation) amène les ancres le plus près possible des spawns, puis calcule pour chaque ancre un **décalage** (position et rotation du spawn par rapport à l'ancre). Un **trait jaune** relie chaque ancre à son spawn ; le rapport indique l'écart de chacune, avec un avertissement au-delà de 0,5 m.
3. **Enregistrer** — *« Enregistrer dans Assets/StreamingAssets/ancres.json »*. Le fichier est **embarqué dans le build** : c'est lui que le jeu lit.

**Format de `ancres.json`** (un enregistrement par activité) :

| Champ | Rôle |
|-------|------|
| `label` | Nom de l'activité : **clé de correspondance avec le slot du `GameManager`** (doit être identique) |
| `cloudAnchorId` | ID du Cloud Anchor hébergé |
| `position`, `rotation` | Pose de l'ancre dans le repère de la session de calage |
| `hasOffset`, `offsetPosition`, `offsetRotation` | Décalage calculé par le recalage : la position du spawn à l'exécution est la pose réelle de l'ancre composée avec ce décalage |
| `hostedAtUtc`, `ttlDays`, `calageSessionId` | Traçabilité de l'hébergement |

Points d'attention :

- Le **libellé** d'une activité doit être **strictement identique** dans la scène et dans le JSON ; sinon l'ancre est ignorée.
- Mettre le décalage de position à `0` pour une ancre fait apparaître l'activité **exactement sur le point touché au calage**.
- Relancer *Recaler* puis *Enregistrer* **recalcule** les décalages : à ne faire que si c'est voulu.
- Après toute modification de `ancres.json`, il faut **rebuilder** (le téléphone lit la copie embarquée dans l'APK).

---

## 4. Phase de jeu

C'est la version destinée aux joueurs (*Calage Only Build* décoché, *Auto Start Game* coché). L'interface est volontairement minimale : l'image caméra, le logo et une **fenêtre d'état**, **sans aucun bouton**.

**Déroulé :**

1. **Démarrage automatique** : l'application lit `ancres.json` (livré dans l'APK), initialise la session AR, puis demande à Google de retrouver **les quatre ancres en parallèle**. Le texte d'état indique la progression (*« Ancres reconnues : n/4 »*).
2. **Reconnaissance** : en filmant la salle, ARCore reconnaît les ancres les unes après les autres. Chaque ancre reconnue déplace le spawn de son activité à sa position réelle (pose de l'ancre composée avec le décalage du recalage).
3. **Lancement d'une activité** : **une seule activité tourne à la fois**. Elle se charge quand le joueur s'approche de son point d'apparition et se **décharge quand il s'en éloigne**. Une ancre reconnue reste suivie : l'activité redémarre quand le joueur revient.
4. **Jouer** : chaque activité est un prefab (`PB_Act1` à `PB_Act4`) instancié sous son spawn, avec sa propre interface (tutoriel, HUD, victoire). Le `GameManager` prépare ce que les scènes d'origine faisaient « à la main » : activation des éléments de la bombe, tutoriel de l'activité 2, sac posé au sol, etc.

**Réglages de proximité** (composant `GameManager`, section *« Jeu : une seule activité à la fois »*) :

| Paramètre | Rôle |
|-----------|------|
| `Activity Enter Meters` | Distance (horizontale) en dessous de laquelle une activité se lance |
| `Activity Leave Meters` | Distance au-delà de laquelle l'activité se décharge. **Doit rester strictement supérieure** à *Enter*, sinon l'activité clignote |
| `Activity Switch Margin Meters` | Écart de distance exigé pour passer directement d'une activité à une autre proche |
| `Simulated Recognition Meters` | Simulation dans l'éditeur uniquement |

**Simulation dans l'éditeur.** Sans ARCore, `Simulate In Editor` considère qu'une ancre est « reconnue » quand la caméra s'approche de son spawn : on peut tester le chargement/déchargement des activités sans téléphone (le recalage et la reconnaissance réelle ne se testent que sur appareil).

---

## 5. Installation et build

**Prérequis**

- Unity **6000.3.24f1** avec le module **Android Build Support** (JDK et SDK/NDK inclus).
- Un téléphone Android compatible **ARCore**, avec le **débogage USB** activé.
- Un projet **Google Cloud** avec l'**API ARCore** activée et un client **OAuth Android** (nom de package + SHA-1 du keystore de signature) pour l'authentification *Keyless* des Cloud Anchors.

**Ouverture**

1. Cloner le dépôt et l'ouvrir avec Unity Hub (la première ouverture régénère le dossier `Library`).
2. ⚠️ Le paquet **Gsplat** (`wu.yize.gsplat`) est référencé dans `Packages/manifest.json` par un **chemin local** (`file:…`) : à **remplacer par le chemin ou la source du paquet sur votre machine** avant d'ouvrir le projet.
3. Package Android : `com.unity.ARBewareOfTheGrinch`.

**Construire**

- *Build de jeu* : scène `Assets/Stanislas_PointAndShoot/PointAndShoot.unity`, **Calage Only Build ⬜ / Auto Start Game ✅**, puis *File ▸ Build And Run* (vérifier que `Assets/StreamingAssets/ancres.json` est à jour).
- *Build de calage* : mêmes réglages avec **Calage Only Build ✅ / Auto Start Game ⬜**, puis suivre la [phase de calage](#3-phase-de-calage-et-de-recalage).

---

## 6. Organisation du dépôt

```
Assets/
├── Stanislas_PointAndShoot/   Scène principale PointAndShoot, GameManager, calage / recalage,
│   ├── C#/                    AnchorStore, AnchorRecalibration, CalageToolsUI, outil d'éditeur…
│   ├── Prefab/                PB_Act1 … PB_Act4 : les 4 activités, instanciées au spawn
│   └── Import 3D/             Scan 3D de la salle (Gaussian Splatting) et assets associés
├── Chris/                     Scripts, prefabs et UI des activités 1, 3 et 4
├── InesGiftThrown/            Activité 2 (lancer de cadeaux) et variante de la bombe
├── Scenes/                    Scènes de test et scènes AR autonomes de chaque activité
├── StreamingAssets/           ancres.json : IDs et décalages des ancres (embarqué dans le build)
└── XR/, XRI/, Samples/        Configuration AR / XR Interaction Toolkit
```

---

## 7. Auteurs

Projet réalisé par les étudiants du **Master 2 MTI3D — ENSAM**.

Contributeurs GitHub : **Chrismeyer84**, **Inalys**, **Kanha-peche**.

P.S : Le projet fonctionnel a été push sur la branche : Stanislas_PointAndShoot (je sais pas si le main a tout les fichier nécessaires ¯\\_(ツ)_/¯ )
