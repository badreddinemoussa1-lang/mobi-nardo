# Moto Mobi Nardo

Application ASP.NET Core MVC (.NET 10) de gestion d’une concession moto à Bouskoura. Le catalogue public, l’espace client et l’administration utilisent la même base de données.

## Démarrage

Lancez `dotnet run` depuis le dossier du projet. Ouvrez l’adresse indiquée par .NET.

- Le site public s’ouvre à `/`. Le stock se filtre dans `/motos`, et les demandes s’envoient depuis `/contact`, avec ou sans moto et avec ou sans compte. Les données publiques sont également disponibles via `GET /api/motos` et `GET /api/motos/{id}`.
- `/Account/Register` crée un compte client. `/Account/Login` ouvre l’espace correspondant au type de compte. Le client retrouve ses favoris, demandes, achats et factures dans **Mon espace**.
- Pour une nouvelle installation, créez le premier administrateur à `/Account/Setup`. En production, cette page exige la clé configurée par `MOBI_NARDO_BOOTSTRAP_KEY`. Les administrateurs existants conservent leurs identifiants.

## Gestion de la concession

Créez les marques et modèles avec leur cylindrée, puis les fiches de stock avec leur prix, état, année, kilométrage facultatif et photo. Les nouvelles fiches d’occasion représentent un véhicule chacune. Retirer une fiche du catalogue préserve ses ventes. Une vente confirmée réduit le stock dans la même transaction. La facture HTML et le PDF utilisent le prix, le véhicule et les coordonnées de facturation conservés lors de la vente.

Les demandes suivent les étapes **Nouvelle → En cours → Contactée → Convertie ou Clôturée**. Le changement de statut et l’enregistrement d’une vente sont deux actions indépendantes. Les notes de suivi sont réservées à l’administration.

Pour rattacher une demande visiteur, vérifiez son titulaire et associez-la à une fiche sans compte. Après vérification en personne de l’identité et des justificatifs, générez un code dans cette fiche. Le client peut le saisir dans **Mon profil** pour rattacher les demandes et les achats de la fiche à son compte. Le code est valable 24 heures et utilisable une fois. Les rapprochements se font avec ce code, sans correspondance automatique des coordonnées.

Les coordonnées et paramètres fiscaux de la concession se modifient dans **Coordonnées et facturation**. `BusinessProfile` dans `appsettings.json` fournit les valeurs de départ.

## Stockage et mise à niveau

SQLite utilise `App_Data/moto-mobi-nardo.db` ou le répertoire `MOBI_NARDO_DATA_PATH`. La production peut utiliser PostgreSQL via `DATABASE_URL`, `POSTGRES_URL` ou la chaîne de connexion PostgreSQL existante. Les nouvelles photos sont stockées dans la base. Les anciennes photos sur disque restent lues depuis le dossier `uploads` d’origine.

Sauvegardez la base et le dossier des anciennes photos avant la première mise en route de cette version. L’application applique les migrations EF Core au démarrage et crée une sauvegarde `.bak` à côté d’une base SQLite existante avant sa migration. La migration reprend les marques et modèles du catalogue, conserve les anciens statuts de demande et laisse la table des demandes commerciales historiques dans la base, sans page d’accès. Pour les anciennes ventes, le premier démarrage fige les dernières coordonnées et désignations disponibles. Un retour à la version précédente nécessite la restauration de la sauvegarde.

Consultez [DEPLOYMENT.md](DEPLOYMENT.md) pour l’hébergement et le [diagramme de classes](docs/plantuml/02-classes.puml) pour le modèle.

## Vérification locale

Démarrez une instance de démonstration avec une base neuve dans un répertoire nommé `mobi-nardo-demo`. Le script `tools/Start-Demo.ps1` prépare ce mode sous PowerShell. Exécutez ensuite le parcours automatisé avec l’URL de cette instance.

```sh
python3 tools/Test-Dealership.py http://127.0.0.1:5193
```

Le test crée des données fictives dans la base de démonstration.
