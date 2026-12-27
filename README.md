# Dust Hunters

Jeu de réalité mixte pour Meta Quest 3S et Quest 3 : votre véritable aspirateur capture des créatures virtuelles pendant que vous nettoyez vraiment.

![Dust Hunters](store/art/cover-hero-3000x900.png)

Le jeu suit la tête de l'aspirateur et note le sol qu'elle a parcouru. **Il mesure une surface couverte, pas la propreté réelle du sol.** Tout reste sur le casque : aucun compte, aucun serveur, aucune image enregistrée.

## État

Version de travail, jamais essayée sur un casque. La [liste des fonctions et des limites](docs/etat.md) dit ce qui est vérifié et comment.

## Documentation

| Sujet | Document |
|---|---|
| Ouvrir, simuler, compiler et installer par ADB | [docs/compilation.md](docs/compilation.md) |
| Architecture | [docs/architecture.md](docs/architecture.md) |
| Premier essai sur casque | [docs/essai-casque.md](docs/essai-casque.md) |
| Intégration continue, secrets et publication | [docs/publication.md](docs/publication.md) |
| Marqueur à imprimer (facultatif) | [docs/marker/marker-80mm.pdf](docs/marker/marker-80mm.pdf) |
| Fiche du Store et étapes manuelles | [store/liste-de-controle.md](store/liste-de-controle.md) |
| Composants tiers | [THIRD_PARTY.md](THIRD_PARTY.md) |

## Vérifier rapidement

```sh
dotnet test dotnet/Tests
python3 -m unittest discover -s tools/ci/tests
```

Aucune licence n'a encore été choisie pour ce dépôt : le code est visible, mais sa réutilisation n'est pas autorisée par défaut.
