# Premier essai sur casque

Prévoyez 30 minutes, une pièce éclairée, l'aspirateur et un mètre ruban. Arrêtez-vous dès que quelque chose vous gêne. Pas d'escalier dans la zone.

## 1. Démarrage

- [ ] Le jeu s'ouvre sur la pièce réelle, en couleur.
- [ ] Les textes sont nets et les boutons répondent à la manette et à la main.
- [ ] Les autorisations de pièce et de caméra s'affichent.

## 2. Sol

- [ ] Le contour de la pièce suit les murs à moins de 10 cm.
- [ ] Le tracé au sol ne flotte pas et ne s'enfonce pas.
- [ ] Après avoir retiré puis remis le casque, tout est resté en place.

## 3. Suivi sans marqueur

- [ ] Notez la lisibilité annoncée à la fin de la calibration.
- [ ] Activez **Réglages > Diagnostic du suivi**.
- [ ] Tête immobile : notez le tremblement.
- [ ] Poussez la tête de 1 m le long du mètre ruban avec **Mesurer depuis ici** : notez la distance affichée.
- [ ] Aspirez normalement pendant 2 minutes : notez les mesures valides et les pertes.
- [ ] Tournez la tête, passez sous une table, croisez le câble.
- [ ] Soulevez la tête de 15 cm : la couverture doit s'arrêter.
- [ ] Exportez le journal.

| Critère | Bon | À améliorer |
|---|---|---|
| Erreur sur 1 m | moins de 3 cm | plus de 5 cm |
| Mesures valides | plus de 80 % | moins de 60 % |
| Tremblement | moins de 5 mm | plus de 15 mm |

En dessous, refaites les mêmes mesures avec le [marqueur](marker/marker-80mm.pdf), puis avec une manette fixée.

## 4. Mission

- [ ] La trace verte correspond au passage réel.
- [ ] Les créatures restent au sol et ne traversent pas les meubles.
- [ ] Retirer le casque met le jeu en pause.
- [ ] Le résultat s'affiche et la progression est conservée après un redémarrage.

## 5. Performance

```sh
adb logcat -s VrApi
```

La ligne `FPS=` doit rester à 72 au minimum pendant une mission.
