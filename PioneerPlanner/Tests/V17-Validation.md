# PioneerPlanner — V17 : clôture de la phase optimiseur

Base : V16.9.5 validée par l'utilisateur. Ce patch conserve le moteur de recherche, les tables de données, les recettes et les formats de sauvegarde.

## Correctifs

- Une règle commune (`OptimizerMags.CanPlanNew`) autorise la planification depuis un Mag neuf uniquement pour un nouveau Mag valide de niveau 200. Un Mag conservé ne déclenche pas un parcours depuis zéro, dans l'optimiseur, le comparateur ou la fiche personnage.
- Un build cible avec Mag conservé est signalé comme à revoir si les caractéristiques du Mag actuel ont changé. La progression ordinaire reste autorisée ; les quantités de matériaux réellement consommées ne sont pas modifiées.
- Une annulation reçue juste avant la présentation du résultat empêche sa publication.
- La note HP/TP du build cible utilise la même explication que les autres interfaces.
- Le 36e groupe de régression couvre la règle de planification, l'association d'un build avec Mag conservé, la restauration depuis une sauvegarde et les changements du personnage.

## Validation Windows

Extraire dans le dossier contenant `PioneerPlanner.csproj` et remplacer les fichiers du patch.
Compiler en Release et lancer `Tests/Run-Regression.cmd`. Résultat attendu : `RESULT: 36 groups passed, 0 failed.`

Contrôles manuels :
- Avec un personnage existant, optimiser en conservant son Mag : aucune action de planification d'un nouveau Mag ne doit être proposée, y compris après comparaison et chargement du build.
- Sans conserver le Mag, optimiser puis ouvrir le planificateur : la classe, le Section ID, les quatre statistiques et la forme rare éventuelle doivent correspondre au build.
- Associer un build à un personnage, modifier ses matériaux ou le Mag conservé, puis rouvrir le build cible : les données réelles restent indépendantes et les écarts irréversibles sont signalés.
- Annuler une recherche, vérifier les boutons, sauvegarder et rouvrir un build, tester les deux langues.
- Rejouer les cas Sato/HUmar Viridia, FOmarl Whitill 5/32/18/145 et les parcours coûteux corrigés en V16.9.5.

## Limites

Contrôles statiques seulement pour ce patch ; SDK .NET et WPF indisponibles dans l'environnement de préparation. La compilation et le passage des 36 groupes doivent être confirmés sur Windows. La recherche conjointe reste heuristique, les statistiques naturelles intermédiaires et l'ATA ne sont pas toutes certifiées sur console, les effets spéciaux et résistances ne sont pas simulés. Les répartitions numériques de Mag sans forme imposée nécessitent toujours une recherche de parcours. Les cellules de Mag sont intégrées au simulateur, mais pas à la planification automatique. L'option The Mag Farm de SCHTserv est reportée.
