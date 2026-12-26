![Version du code](https://img.shields.io/badge/Source%20version-1.0.1-0891b2)
![Release](https://img.shields.io/github/v/release/PioneerPlanner/PioneerPlanner?label=Release&color=0891b2)
![Windows](https://img.shields.io/badge/Windows-x64-0078D6)
![Languages](https://img.shields.io/badge/Languages-English%20%2F%20French-blue)
![Price](https://img.shields.io/badge/Price-Free-green)
![Source](https://img.shields.io/badge/Source-Available-66528C)

# PioneerPlanner

[English / Français : présentation principale](README.md#français) · [Téléchargement](https://github.com/PioneerPlanner/PioneerPlanner/releases/latest)

PioneerPlanner est un logiciel gratuit, indépendant et non officiel pour **Phantasy Star Online Episode I & II sur GameCube**, disponible sous Windows x64. Prépare tes personnages, optimise tes builds, élève tes Mags, consulte les encyclopédies et organise tes objectifs de farm. Fonctionne hors ligne, sans compte ni publicité.

[![Télécharger pour Windows x64](https://img.shields.io/badge/T%C3%A9l%C3%A9charger-Windows%20x64-0891b2?style=for-the-badge)](https://github.com/PioneerPlanner/PioneerPlanner/releases/latest)

[Toutes les versions](https://github.com/PioneerPlanner/PioneerPlanner/releases) · [Captures d’écran](#screenshots--captures-décran) · [Historique](CHANGELOG.md) · [Signaler un bug](https://github.com/PioneerPlanner/PioneerPlanner/issues/new/choose)

### Fonctionnalités

- **Mes personnages** — Gérer plusieurs personnages parmi les 12 classes et les 10 Section ID ; suivre le niveau, les matériaux, le Mag, les unités, les statistiques réelles et le build cible. Visualiser les réserves et plafonds.
- **Optimiseur** — Préparer un build à un niveau choisi ou au niveau 200, fixer des priorités, conserver un Mag ou imposer des unités. Comparer jusqu’à quatre propositions, repérer les points perdus et les matériaux restants, exporter et associer un objectif sans remplacer la progression réelle.
- **Gestion des Mags** — Consulter les formes, tables de nourriture, conditions d’évolution et Photon Blasts. Simuler chaque nourriture, planifier une répartition cible avec étapes, transferts, liste de courses et coût indicatif. Suivre un parcours, sauvegarder et exporter.
- **Objets et équipements** — Rechercher en FR/EN ou par code ; filtrer les armes, armures, boucliers, unités, Mags et consommables. Voir rareté, caractéristiques, prérequis, classes compatibles, résistances, combinaisons et références d’acquisition.
- **Techniques** — Consulter les 19 techniques, plafonds par classe et disponibilité des disques par zone, difficulté et mode. Estimer les dégâts avec bonus de classe, d’équipement et résistances ennemies.
- **Boutiques** — Consulter les armes, équipements défensifs, objets et disques vendus, selon le niveau du personnage, la difficulté et le Section ID lorsque pertinent.
- **Monstres** — Explorer les ennemis, variantes rares et boss des épisodes I et II ; consulter HP, EXP, caractéristiques, résistances, faiblesses élémentaires et références de drop.
- **Tables de drop et collection** — Comparer les 10 Section ID, difficultés et zones ; retrouver les sources d’un objet, cocher les objets obtenus, suivre la progression et les objectifs de farm.
- **Paramètres et sauvegardes** — Interface français/anglais, profils locaux, sauvegardes et exports. Version portable avec runtime .NET inclus.

### Nouveautés de la v1.0.1

- Correction de cinq icônes de Photon Blasts et amélioration des descriptions d’évolution des Mags.
- Personnalisation des portraits de Mags et harmonisation de la traduction du mode « Stats max. ».
- Validation renforcée des sauvegardes de Mags, sans changement du format.
- Nouveaux contrôles de régression sur les identifiants et les évolutions rares des Mags.

[Historique complet](CHANGELOG.md)

### Installation et mise à jour

1. Télécharge le dernier ZIP Windows x64 depuis [les Releases GitHub](https://github.com/PioneerPlanner/PioneerPlanner/releases).
2. Ferme PioneerPlanner et sauvegarde le dossier `%LOCALAPPDATA%\PioneerPlanner` ainsi que tes exports de Mags et de builds avant la mise à jour.
3. Extrais **l’intégralité de l’archive** dans un nouveau dossier. Garde Data, Assets et les DLL à côté de `PioneerPlanner.exe`.
4. Lance `PioneerPlanner.exe`. Le runtime .NET est inclus.

Toutes les installations sous un même compte Windows partagent les mêmes profils locaux. L’exécutable est non signé ; SmartScreen peut afficher un avertissement. Garde les protections Windows activées.

### Version du jeu et limites

PioneerPlanner est dédié à PSO Episode I & II sur GameCube. Certaines valeurs de progression, les arrondis en banque/transfert des Mags, les taux de drop et des illustrations restent à confirmer. Les dégâts des techniques sont estimatifs et non validés sur GameCube. L’optimiseur et le planificateur ne garantissent pas un optimum global. Voir la [provenance des données](docs/DATA-SOURCES.md) et les [vérifications](docs/VALIDATION-v1.0.1.md).


## Screenshots / Captures d’écran

Screenshots from v1.0.0; the v1.0.1 changes are minor corrections. / Captures de la v1.0.0 ; la v1.0.1 apporte des corrections mineures.

### Command center / Centre de commandement

![Dashboard](screenshots/v1.0.0/01.png)

### Character management / Gestion des personnages

![Character sheet](screenshots/v1.0.0/03.png)

### Build optimizer / Optimiseur de personnages

![Optimizer](screenshots/v1.0.0/07.png)

### MAG planner / Planificateur de Mags

![Feeding route](screenshots/v1.0.0/11.png)

### Equipment encyclopedia / Encyclopédie des objets

![Item encyclopedia](screenshots/v1.0.0/15.png)

### Technique simulator / Simulateur de techniques

![Technique simulator](screenshots/v1.0.0/19.png)

### Drop charts and collection / Tables de drop et collection

![Drop chart](screenshots/v1.0.0/12.png)

### Monster encyclopedia / Encyclopédie des monstres

![Monsters](screenshots/v1.0.0/23.png)

**[See all 23 screenshots / Voir les 23 captures](screenshots/README.md)**

- [Changelog / Historique](CHANGELOG.md)
- [Roadmap / Feuille de route](docs/ROADMAP.md)
- [Documentation index / Index de la documentation](docs/README.md)
- [Data sources / Provenance](docs/DATA-SOURCES.md)
- [Validation / Vérifications](docs/VALIDATION-v1.0.1.md)
- [Build notes / Compilation](docs/BUILD.md)
- [SHA-256 checksums / Sommes de contrôle](SHA256SUMS.txt)
- [Credits / Crédits](docs/CREDITS.md)
- [Legal / Mentions](docs/LEGAL-FR-EN.md)
- [Third-party notices / Notices tierces](docs/THIRD-PARTY-NOTICES.md)
- [License / Licence](LICENSE.txt)

## Code et transparence

PioneerPlanner est développé de manière indépendante avec l’assistance de ChatGPT (OpenAI), comme indiqué dans les [crédits](docs/CREDITS.md). Le code est consultable sous une [licence à code source accessible](LICENSE.txt), et non une licence open source. Les données du jeu et illustrations binaires sont exclues de l’arborescence publique des sources. Le ZIP Windows est destiné aux joueurs.

Projet communautaire indépendant, ni affilié ni approuvé par SEGA, Sonic Team ou Nintendo. Les droits des ressources tierces appartiennent à leurs titulaires.
