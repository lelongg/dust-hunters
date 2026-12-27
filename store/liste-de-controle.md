# Publication sur le Meta Horizon Store

Tailles et limites relevées dans la documentation de Meta (copie du 29 septembre 2026). Vérifiez-les dans le tableau de bord avant l'envoi.

## Prêt dans le dépôt

- [x] Icône 512 × 512 et icône détourée 180 × 180
- [x] Couvertures 3000 × 900, 2560 × 1440, 1440 × 1440, 1008 × 1440 et 1080 × 360
- [x] Logo transparent 9000 × 1440
- [x] [Fiche en français](fiche.fr.md) et [en anglais](fiche.en.md), 500 et 1500 caractères au plus
- [x] [Page d'assistance](assistance.md)
- [x] [Notes pour l'examinateur](notes-examinateur.md), avec la méthode par marqueur

## À faire par vous

- [ ] Créer l'organisation et l'application dans le [tableau de bord](https://developers.meta.com/horizon/manage/), et vérifier l'identité de l'éditeur
- [ ] Vérifier que le nom « Dust Hunters » est disponible
- [ ] Vérifier l'identifiant `com.lelongg.dusthunters`, définitif après le premier envoi. Il se change dans `ProjectConfigurator.cs` et `verify_apk.py`
- [ ] Compléter la [politique de confidentialité](confidentialite.md) et la publier à une adresse publique
- [ ] Prendre cinq captures 2560 × 1440 sur le casque, sans texte ajouté
- [ ] Tourner une bande-annonce de 30 secondes à 2 minutes, si le tableau de bord la demande
- [ ] Remplir l'auto-certification du groupe d'âge
- [ ] Remplir le questionnaire de classification IARC
- [ ] Déclarer l'usage des données : caméras, pièce, mains, sans collecte
- [ ] Choisir le prix, les pays et les appareils, Quest 3 et 3S
- [ ] Créer les canaux Alpha, Beta et RC et inviter les testeurs
- [ ] Configurer les [secrets](../docs/publication.md)
- [ ] Soumettre à l'examen

## Exigences techniques (VRC)

| Exigence | État |
|---|---|
| APK signé, ARM64, SDK 32 à 34, manifeste | Contrôlé à chaque build |
| Aucune permission superflue | Contrôlé à chaque build |
| 72 images par seconde au minimum | À mesurer sur casque |
| Aucun plantage pendant 45 minutes | À essayer sur casque |
| Pause au retrait du casque et à l'ouverture du menu | Règle testée, à essayer |
| Recentrage sans décalage | À essayer |
| Jeu utilisable sans autorisation | Prévu, à essayer |
| Premier affichage rapide, sans écran noir | À essayer |
| Textes lisibles, confort | À essayer |
| Mains et manettes | À essayer |
