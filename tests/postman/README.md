# Funkcionalni testi (Postman / Newman)

Kolekcija `PojejMe.postman_collection.json` (Postman Collection v2.1) pokrije vse controllerje API-ja:
uporabnike in prijavo, profil, živila, shrambo, recepte, ocene, priljubljene recepte, nakupovalni seznam
in hranilno vrednost živil ter odjavo
(GET, POST, PUT, DELETE ter pozitivni in negativni scenariji: 400, 401, 403, 404, 409).

Zahtevki so verižni (žetoni in Id-ji se shranijo v spremenljivke kolekcije), zato kolekcijo vedno
zaženi v celoti, od zgoraj navzdol. Vsak zagon ustvari nove uporabnike in živila (oznaka `sufiks`),
zato jo lahko poganjaš večkrat zapored na isti bazi.

## Lokalni zagon

```bash
docker compose up -d                      # baza MySQL
cd PojejMe.Api && dotnet run              # API na http://localhost:5165 (pusti odprto)

# v drugem terminalu, v korenu repozitorija
npm install -g newman                     # enkrat
newman run tests/postman/PojejMe.postman_collection.json
```

Drug naslov API-ja: `newman run ... --env-var "baseUrl=http://localhost:8080"`.

## V Postmanu

Import → izberi `PojejMe.postman_collection.json` → desni klik na kolekcijo → Run collection.

## V cevovodu

Job `functional-tests` v `.github/workflows/docker.yml` zgradi Docker sliko, zažene MySQL in API
ter izvede kolekcijo z Newmanom. Slika se objavi na Docker Hub in namesti v Azure samo,
če uspejo enotski (`PojejMe.Tests`, MSTest) in funkcionalni testi.
