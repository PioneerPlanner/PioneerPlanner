# PioneerPlanner

[![Télécharger pour Windows x64](https://img.shields.io/badge/Télécharger-Windows%20x64-0891b2?style=for-the-badge)](https://github.com/PioneerPlanner/PioneerPlanner/releases/latest) ![Version](https://img.shields.io/badge/Version-1.0.1-0891b2)

**Le compagnon gratuit et hors ligne de Phantasy Star Online Episode I & II sur GameCube.** Prépare tes personnages, élève tes Mags, consulte les équipements et organise tes objectifs de farm. Sans compte, publicité ou connexion nécessaire.

[English](README.md) · [Les 23 captures](screenshots/README.md) · [Historique](CHANGELOG.md) · [Signaler un bug ou proposer une idée](https://github.com/PioneerPlanner/PioneerPlanner/issues/new/choose)

![Accueil — v1.0.0](screenshots/v1.0.0/01.png)

## Fonctionnalités

| Module | Ce que tu peux faire |
|---|---|
| **Mes personnages** | Gérer plusieurs personnages parmi les 12 classes et les 10 Section ID ; suivre le niveau, les matériaux, le Mag, les unités, les statistiques réelles et le build cible. Visualiser les réserves et plafonds. |
| **Optimiseur** | Préparer un build à un niveau choisi ou au niveau 200, fixer des priorités, conserver un Mag ou imposer des unités. Comparer jusqu’à quatre propositions, repérer les points perdus et les matériaux restants, exporter et associer un objectif sans remplacer la progression réelle. |
| **Gestion des Mags** | Consulter les formes, tables de nourriture, conditions d’évolution et Photon Blasts. Simuler chaque nourriture, planifier une répartition cible avec étapes, transferts, liste de courses et coût indicatif. Suivre un parcours, sauvegarder et exporter. |
| **Objets et équipements** | Rechercher en FR/EN ou par code ; filtrer les armes, armures, boucliers, unités, Mags et consommables. Voir rareté, caractéristiques, prérequis, classes compatibles, résistances, combinaisons et références d’acquisition. |
| **Techniques** | Consulter les 19 techniques, plafonds par classe et disponibilité des disques par zone, difficulté et mode. Estimer les dégâts avec bonus de classe, d’équipement et résistances ennemies. |
| **Boutiques** | Consulter les armes, équipements défensifs, objets et disques vendus, selon le niveau du personnage, la difficulté et le Section ID lorsque pertinent. |
| **Monstres** | Explorer les ennemis, variantes rares et boss des épisodes I et II ; consulter HP, EXP, caractéristiques, résistances, faiblesses élémentaires et références de drop. |
| **Tables de drop et collection** | Comparer les 10 Section ID, difficultés et zones ; retrouver les sources d’un objet, cocher les objets obtenus, suivre la progression et les objectifs de farm. |
| **Paramètres et sauvegardes** | Interface français/anglais, profils locaux, sauvegardes et exports. Version portable avec runtime .NET inclus. |

## Aperçu

Captures de la v1.0.0 ; quelques détails ont été corrigés depuis dans la v1.0.1.

| Optimiseur | Gestion des Mags |
|---|---|
| [![Optimiseur](screenshots/v1.0.0/07.png)](screenshots/v1.0.0/07.png) | [![Parcours Mag](screenshots/v1.0.0/11.png)](screenshots/v1.0.0/11.png) |

| Collection | Techniques |
|---|---|
| [![Collection](screenshots/v1.0.0/13.png)](screenshots/v1.0.0/13.png) | [![Simulateur](screenshots/v1.0.0/19.png)](screenshots/v1.0.0/19.png) |

**[Voir les 23 captures classées par fonctionnalité](screenshots/README.md)**

## Installation et mise à jour

1. Télécharge le ZIP Windows x64 depuis [la dernière version](https://github.com/PioneerPlanner/PioneerPlanner/releases/latest).
2. Ferme l’application et sauvegarde tout le dossier `%LOCALAPPDATA%\PioneerPlanner`, ainsi que les exports de Mags et builds.
3. Extrais l’intégralité du ZIP dans un nouveau dossier. Garde `Data`, `Assets` et les DLL à côté de `PioneerPlanner.exe`.
4. Lance `PioneerPlanner.exe`. Le runtime .NET est inclus. L’exécutable est non signé ; SmartScreen peut afficher un avertissement. Garde les protections Windows activées.

Toutes les installations sous un même compte Windows partagent les mêmes profils locaux.

## Limites

- Dédié aux épisodes I et II sur GameCube.
- Les dégâts de techniques sont des estimations ; certains coefficients de référence ne sont pas vérifiés sur GameCube. La saisie manuelle et les dégâts observés restent utiles.
- Certaines valeurs de progression, les arrondis en banque/transfert des Mags, des taux de drop et des illustrations restent à confirmer. Les taux bruts ou incertains sont signalés lorsque possible.
- Les recherches de builds et de parcours sont bornées et ne garantissent pas un optimum global. Vérifie les résultats en jeu.

## Documentation et contributions

[Historique](CHANGELOG.md) · [Feuille de route](ROADMAP.md) · [Provenance](DATA-SOURCES.md) · [Crédits](CREDITS.md) · [Mentions](LEGAL-FR-EN.md) · [Licence](LICENSE.txt) · [Notices tierces](THIRD-PARTY-NOTICES.md) · [Compilation](BUILD.md) · [Sommes SHA-256](SHA256SUMS.txt)

Le code est consultable sous une [licence à code source accessible](LICENSE.txt), et non une licence open source. Les données du jeu et illustrations binaires sont exclues de l’arborescence publique des sources. Le ZIP Windows est le paquet destiné aux joueurs.

Projet communautaire indépendant, ni affilié ni approuvé par SEGA, Sonic Team ou Nintendo. Les droits des ressources tierces appartiennent à leurs titulaires ; la mention des crédits ne vaut pas autorisation de redistribution.
