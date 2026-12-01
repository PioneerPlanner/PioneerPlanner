# PioneerPlanner — V16.3.1

La V16.3.1 conserve les 18 groupes et ajoute au dernier groupe les huit caractéristiques sur les 2 400 profils, le TP indirect via MST, les Forces et les androïdes. L’interface montre le budget restant sans saisie manuelle. Le moteur automatique reste à développer.

Cette suite de régression indépendante référence l'assemblage réel de PioneerPlanner. La V16.2 ajoute un groupe de contrôle des références GameCube et conserve les quinze groupes précédents. Aucun package NuGet de test supplémentaire n'est requis. 

## Installation et exécution (Windows)

1. Extraire le patch dans le dossier contenant `PioneerPlanner.csproj`, remplacer les fichiers existants et conserver le dossier `Tests`.
2. Recharger le projet dans Visual Studio si nécessaire, puis compiler en Release.
3. Double-cliquer sur `Tests/Run-Regression.cmd` (ou lancer la commande ci-dessous depuis le dossier du projet).

```powershell
dotnet run --project Tests/Regression/PioneerPlanner.Regression.csproj --configuration Release -- Data
```

Le SDK .NET 10 et les composants WPF sont nécessaires, comme pour le projet principal. Les tests ne modifient pas les personnages, les sauvegardes utilisateur ou la préférence linguistique. Les fichiers de sauvegarde de test sont temporaires. Un code de sortie 0 indique la réussite des groupes, 1 une erreur de test; une erreur de compilation est également signalée par le lanceur. La console reste ouverte à la fin.

## Couverture

- Identifiants et ordre des classes, Section ID, Photon Blasts, aliments et prix; tables d'alimentation.
- État initial, copie de l'état, gains d'un aliment et plafonds du simulateur.
- Catalogue: 1 962 recettes (569 au niveau 100, 1 393 au niveau 200), 2 133 083 opérations.
- Rejeu de chaque recette via `MagRecipeValidator.Replay`, forme finale, statistiques, ordre des PB, coûts et liste de courses. Les identifiants des recettes en échec sont affichés.
- Route témoin Sato: niveau 100, DEF/POW/DEX/MIND 5/50/45/0, 551 aliments, 83 700 mesetas, PB 4/3/0.
- Rejet des recettes invalides, recherche avancée et propriétaire imposé, petite recherche bornée et annulation.
- Comptage des changements d'aliment et des transferts, y compris après évolution rare.
- Sauvegarde/chargement avec historique, instantanés d'annulation, lots, compatibilité sans métadonnées de lots et rejet d'une version inconnue.
- Traductions françaises et anglaises sélectionnées, sans modifier la langue enregistrée.

- Optimiseur : les 12 classes, import sans référence mutable, conservation des données, niveaux et erreurs localisées.

- Personnages : inférence des matériaux, conservation des excédents et limites de consommation.
- Catalogue des personnages : 12 classes, 200 niveaux chacune, 2 400 profils, progression EXP, valeurs naturelles et cohérence interne des plafonds et du TP.
- 7 200 scénarios de personnages : trois répartitions de matériaux par classe et niveau, valeurs brutes et plafonnées, sérialisation des profils et instantanés de l’optimiseur. Aucune sauvegarde réelle utilisée.

## Validation manuelle finale dans Visual Studio

- [ ] Compiler le projet principal, relever erreurs et avertissements.
- [ ] Exécuter `Tests/Run-Regression.cmd`, vérifier les 20 groupes et le rejeu de toutes les recettes.
- [ ] Simulateur : créer un MAG, nourrir un aliment puis un lot, annuler les deux, sauvegarder et recharger.
- [ ] Planificateur : générer des parcours standard, avancé et libre; vérifier restrictions d'aliments, transferts, coûts et quantités; annuler une recherche longue.
- [ ] Export TXT : vérifier les étapes, la liste de courses, les coûts et les traductions dans les deux langues.
- [ ] Encyclopédie, personnages : ouvrir les fiches, tester les matériaux, MAG et unités; vérifier que les sauvegardes existantes sont toujours lisibles.
- [ ] Basculer français/anglais, vérifier les libellés, fermer puis rouvrir l'application.

- [ ] Optimiseur : ouvrir depuis la navigation, créer un profil vierge, importer un personnage et vérifier les valeurs, modifier le niveau cible (0, 201, inférieur au niveau actuel, égal au niveau actuel), fermer et vérifier que le personnage original est inchangé.

## Limites de validation

V16.2 : aucune modification des règles métier ni de `characters.json`. Les 2 400 profils ont passé un contrôle structurel indépendant et les résultats attendus des 7 200 scénarios ont été vérifiés en Python. Les tests C# eux-mêmes restent à lancer sur Windows. La source du catalogue indique que 160 valeurs naturelles sont vérifiées sur console (quatre classes, niveaux 1 à 5) ; les autres sont calculées et restent provisoires. Les références HP/TP ne sont pas des plafonds absolus. Les niveaux 1 et 200 et les six plafonds ont été recoupés avec des références historiques GameCube ; les niveaux intermédiaires ne sont pas certifiés. Voir CharacterStatsAudit.md.


Contrôles statiques effectués: 17 fichiers JSON inchangés par rapport au ZIP initial; 1 962 identifiants de recette distincts; 8 tables de 11 aliments; fichiers de projet XML valides. La compilation et le rejeu C# restent à réaliser sur Windows : l'environnement de préparation ne dispose pas du SDK .NET ni de WPF. Ces tests contrôlent la cohérence du logiciel et les régressions sur ses données existantes; ils ne constituent pas une validation des règles PSO sur console réelle. Les tests d'interface et de recherche exhaustive restent manuels.

## V16.4 — MAG dans l’optimiseur

- Vérifier les 18 groupes, dont les 2 400 projections avec et sans MAG.
- Importer un personnage équipé d’un MAG, cocher/décocher sa conservation : vérifier les colonnes Mag, Actuel, Perdus, le TP indirect et le retour à la projection sans MAG.
- Le nouveau MAG reste à calculer automatiquement en V16.6 ; une répartition valide numériquement ne garantit pas un parcours de nourrissage. ATA naturel provisoire, unités exclues jusqu’en V16.5.

## V16.5 — Unités dans l’optimiseur

- Vérifier les 20 groupes, dont les projections des unités sur les 2 400 profils.
- Standard : deux God/Ability, God/Battle et un slot libre ; modifier le dernier slot pour God/HP (+80 HP) puis Cure/Freeze (aucun bonus direct).
- Max Stats : les slots automatiques n’appliquent aucun bonus avant la recherche V16.6.
- Vérifier les excédents et le TP calculé avec le MST plafonné. Les unités sauvegardées ne sont pas ajoutées au futur build.
- Les effets spéciaux, résistances, armes, armures et variantes +/− ne sont pas simulés. Les valeurs d’unités reposent sur le catalogue existant, non sur un nouvel audit console.

## V16.6 — Première recherche automatique

- Vérifier les 20 groupes et les builds des 12 classes. Lancer Standard, Max Stats et Personnalisé ; les slots libres doivent rester libres et les slots imposés inchangés.
- Tester un HUmar 200 avec 250 Power Materials déjà consommés et un MAG conservé : aucune redistribution ni modification de sauvegarde.
- Les priorités cochées passent avant les autres plafonds. Sans priorité, maximiser d’abord le nombre de plafonds puis la somme des ratios de progression, réduire les excédents puis les matériaux supplémentaires et les slots automatiques occupés. Les budgets HP/TP indépendants sont remplis automatiquement.
- Recherche déterministe approchée : unités automatiques limitées à la plus forte de chaque type de bonus de statistique plafonnée (et slot vide), permutations de priorités et ordres de ressources ; les 12 meilleures combinaisons d’unités sont approfondies. Pas de garantie d’optimalité globale. Les unités de soutien restent sélectionnables manuellement.
- Un MAG numérique de niveau 200 n’est pas une preuve de faisabilité du nourrissage. ATA et données de niveau restent provisoires ; aucun effet spécial, arme, armure ou variante +/− simulé.
- Vérifier l’annulation, les changements de configuration et les traductions. Le résultat est une proposition en lecture seule. La compilation et les tests WPF sont à effectuer sur Windows.
