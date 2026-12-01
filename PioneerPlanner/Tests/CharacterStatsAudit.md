# V16.2 — Audit des statistiques PSO Episode I & II GameCube

## Sources et résultats

- Catalogue existant : `Data/characters.json`. Sa métadonnée indique une extraction de `levels.bin` GameCube et des constantes V3 de newserv. Le fichier original binaire n’a pas été réexaminé pour cet audit.
- [GameFAQs, Max Stats FAQ (GC), ZaxaPac, 2003](https://gamefaqs.gamespot.com/gamecube/516243-phantasy-star-online-episode-i-and-ii/faqs/20904) : comparaison des huit statistiques affichées aux niveaux 1 et 200, puis des six plafonds (ATP, DFP, MST, ATA, EVP, LCK), pour les douze classes. 262/264 valeurs concordent directement.
- Divergence : FOnewm, EVP au niveau 1, 61 dans le guide ci-dessus ; 50 dans le catalogue. Le [tableau GameCube publié le 22 janvier 2003](https://www.jeuxvideo.com/forums/1-3312-8667787-1-0-1-0-0.htm) donne 50 ; le [wiki Ephinea](https://wiki.pioneer2.net/w/Fonewman) donne également 50 (Blue Burst, corroboration secondaire uniquement). Nous conservons 50. Une mesure sur console permettrait de lever définitivement ce doute.
- [newserv, LevelTable.cc](https://github.com/fuzziqersoftware/newserv/blob/master/src/LevelTable.cc) : référence technique citée dans le catalogue existant, non utilisée pour certifier les valeurs intermédiaires lors de cet audit.

- Seconde divergence : RAmarl, DFP niveau 1, 18 dans les deux références historiques, 13 dans notre catalogue et sur [Ephinea](https://wiki.pioneer2.net/w/RAmarl) (Blue Burst). Conservation prudente de 13, en attente de vérification GameCube. Ce point est un test de stabilité, non une référence certifiée.

## Portée

Les 264 valeurs retenues concordent avec le catalogue actuel, dont 263 recoupées avec les références historiques et une valeur litigieuse conservée. Le test supplémentaire fixe les références externes et la valeur litigieuse indépendamment du JSON. Le contrôle de 16 800 différences brutes (7 statistiques × 2 400 profils) est interne et ne constitue pas une confirmation sur console. Aucun chiffre du catalogue ni algorithme de calcul ou d’inférence n’a été modifié. Les statistiques des niveaux intermédiaires, les décimales d’ATA et les formules de HP/TP avec équipement restent à vérifier ; le champ HP/TP max est un repère et non un plafond dur. La source locale mentionne 160 valeurs naturelles observées aux niveaux 1–5 sur quatre classes, non revérifiées ici.

## Validation

Comparaison des 264 valeurs retenues et 16 800 différences brutes exécutée indépendamment en Python : aucune divergence avec les références retenues. Exécution de la suite C# et compilation WPF non disponibles dans l’environnement de préparation ; à confirmer sous Windows. Attendu : 16 groupes réussis, 0 échec.
