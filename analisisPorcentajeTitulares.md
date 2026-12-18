# ComunioAdminTools — Integració de probabilitats de titularitat de FútbolFantasy

## 1. Objectiu

Enriquir l'alineació i/o la plantilla d'un usuari de Comunio amb la probabilitat de titularitat de cada futbolista per a la pròxima jornada, utilitzant les dades de FútbolFantasy.

La predicció ja és elaborada per FútbolFantasy: no cal entrenar un model d'IA ni calcular probabilitats pròpies. El treball consistix a consumir la font, interpretar l'HTML, relacionar els futbolistes entre plataformes i mostrar les dades sense confondre una probabilitat desconeguda amb un 0%.

Este document és una especificació per a Codex. Abans d'implementar, inspecciona el repositori, els DTOs de Comunio, els servicis HTTP i l'arquitectura existent. Reutilitza'ls i respecta les convencions del projecte. No substituïsques la infraestructura ni afegisques dependències si no són necessàries.

## 2. Font d'informació

Pàgina pública de FútbolFantasy específica del mercat de Comunio:

```http
GET https://www.futbolfantasy.com/analytics/comunio/mercado
```

En la inspecció del navegador del 18/12/2026, la pàgina contenia **560 files de futbolistes en el DOM**, encara que la interfície mostrava 20 per pàgina. El control de paginació «Siguiente» tenia un href igual a `#`.

Això suggerix que la paginació és local, però **no s'ha verificat que tots els 560 registres estiguen en el cos HTTP inicial** sense JavaScript. Codex ha de comprovar-ho amb una petició HTTP ordinària abans de donar-ho per fet.

Si els registres estan en l'HTML inicial, descarregar la pàgina una vegada i parsejar tots els jugadors. No fer una petició per futbolista. Si no estan tots disponibles, investigar el mecanisme legítim de càrrega de la web; no pressupostar un endpoint ni eludir controls d'accés.

### Estructura HTML observada

Fragment simplificat de la fila real de Jude Bellingham:

```html
<tr class="elemento_jugador filters_ok clickable"
    data-id="8386"
    data-nombre="jude bellingham"
    data-posicion="Mediocampista"
    data-equipo="15"
    data-valor="20100000">
    <!-- Altres columnes i atributs -->
    <td class="sticky-col">
        <div class="player-widget">
            <div class="player-info">
                <a href="#" class="player-name">
                    <span class="d-none d-md-inline">Jude Bellingham</span>
                    <span class="d-inline d-md-none">Bellingham</span>
                </a>
                <div class="player-equipo">
                    <img alt="Real Madrid" />
                    <span>Real Madrid</span>
                </div>
            </div>
        </div>
    </td>
    <!-- Altres columnes -->
    <td class="text-center rival-cell">
        <span class="rival-probability d-inline-flex flex-column align-items-center justify-content-center"
              title="Jornada 17 · Próximo rival: Deportivo (Fuera)">
            <span class="rival-context-row d-inline-flex align-items-center justify-content-center">
                <span class="font-weight-bold">J17</span>
                <img alt="Deportivo" />
            </span>
            <span class="rival-probability-row d-block">
                <span class="porcentaje-perfil">
                    <span class="probabilidad-widget">
                        <span class="prob-4">90%</span>
                    </span>
                </span>
            </span>
        </span>
    </td>
</tr>
```

S'han omés atributs visuals i altres dades no necessàries; no és una còpia completa de la resposta HTTP.

### Selectors verificats en el DOM

| Dada | Selector CSS / atribut | Exemple |
|---|---|---|
| Fila | `tr.elemento_jugador[data-id][data-nombre]` | — |
| ID FútbolFantasy | `data-id` | `8386` |
| Nom complet | `data-nombre` | `jude bellingham` |
| ID equip FútbolFantasy | `data-equipo` | `15` |
| Nom equip | `.player-equipo span` | `Real Madrid` |
| Posició | `data-posicion` | `Mediocampista` |
| Valor de mercat Comunio | `data-valor` | `20100000` |
| Titularitat | `.rival-cell .probabilidad-widget` | `90%` |
| Jornada | `.rival-context-row .font-weight-bold` | `J17` |
| Context rival | `.rival-probability` atribut `title` | `Jornada 17 · Próximo rival: Deportivo (Fuera)` |

No utilitzar la classe `prob-4` com a valor numèric: cal llegir el text del percentatge. El valor real 0% és vàlid; si falta el node o el text és invàlid, retornar null. Acceptar únicament percentatges entre 0 i 100. No confiar en l'ordre de les columnes ni en la versió mòbil del nom.

La fila també inclou altres atributs de mercat (p. ex. `data-valor1`, `data-valor7`, `data-tendencia`), però queden fora de l'abast inicial.

## 3. Dades d'entrada de Comunio

El JSON de detall de jugador ja conté els camps necessaris. Exemple reduït real (s'han omés identificadors d'usuari, comunitat i altres camps no rellevants):

```json
{
  "playerId": 2682,
  "name": "Cucurella",
  "blogTag": "marc-cucurella",
  "type": "defender",
  "price": 7930000,
  "club": {
    "id": 15,
    "name": "Real Madrid"
  },
  "externalLinks": {
    "blog": {
      "url": "https://magazine.comunio.es/tag/marc-cucurella"
    }
  }
}
```

- El camp principal és **blogTag**, no name.
- Si el DTO existent no deserialitza blogTag, afegir-lo.
- `price` és el valor de mercat actual; no utilitzar `purchaseInfo.price`.
- Si blogTag no està present, no inventar una correspondència. Es pot valorar un fallback explícit al nom normalitzat en una fase posterior, però no forma part del matching acordat.

## 4. Resultats de l'anàlisi real

Mostra verificada el 18/12/2026 per a la jornada 17 (dades de l'API facilitades per l'usuari, contrastades amb el DOM de FútbolFantasy):

| Jugador | ID Comunio | ID FF | blogTag | data-nombre | Equip | ID equip Comunio / FF | Valor en ambdós | Prob. J17 |
|---|---:|---:|---|---|---|---|---:|---:|
| Arnau Ortiz | 4124 | 11579 | arnau-ortiz | arnau ortiz | Atlético | 2 / 2 | 940000 | 50% |
| Yuri Berchiche | 1074 | 735 | yuri-berchiche | yuri berchiche | Athletic | 1 / 1 | 4300000 | 90% |
| Kang-In Lee | 2731 | 6337 | kang-in-lee | kang-in lee | Atlético | 2 / 2 | 10760000 | 50% |
| Pape Gueye | 3387 | 8413 | pape-gueye | pape gueye | Villarreal | 19 / 22 | 8220000 | 70% |
| Cucurella | 2682 | 5013 | marc-cucurella | marc cucurella | Real Madrid | 15 / 15 | 7930000 | 80% |
| Agirrezabala | 3140 | 9213 | julen-agirrezabala | julen agirrezabala | Racing | 14 / 42 | 1550000 | 95% |

Coincidències en esta mostra:

- BlogTag normalitzat vs. data-nombre: **6/6**.
- Nom de Comunio vs. data-nombre: 4/6 (fallen Cucurella i Agirrezabala).
- Valor de mercat: 6/6.
- Nom equip: 6/6.
- ID jugador: 0/6.
- ID equip: 4/6.

Esta mostra no garantix que el matching per blogTag siga universal. Les correspondències no s'han verificat encara per als 560 futbolistes.

### IDs d'equip: no són una clau compartida

| Equip | ID Comunio | ID FútbolFantasy |
|---|---:|---:|
| Athletic | 1 | 1 |
| Atlético | 2 | 2 |
| Betis | 4 | 4 |
| Celta | 5 | 5 |
| Deportivo | 6 | 6 |
| Getafe | 8 | 8 |
| Levante | 10 | 10 |
| Osasuna | 12 | 13 |
| Racing | 14 | 42 |
| Rayo Vallecano / Rayo | 70 | 14 |
| Real Madrid | 15 | 15 |
| Sevilla | 17 | 17 |
| Villarreal | 19 | 22 |

**No fer JOIN pel playerId ni pel club.id.** L'ID d'equip 14, per exemple, representa entitats diferents. Per al desempat, comparar el nom d'equip normalitzat, amb àlies explícits per als equips que apareguen amb denominacions distintes (p. ex. Rayo Vallecano / Rayo).

## 5. Algoritme de matching acordat

La decisió funcional és fer un **matching progressiu**. Només s'apliquen els criteris secundaris quan el criteri anterior retorna més d'una coincidència.

1. Buscar coincidències exactes entre el blogTag de Comunio normalitzat i el data-nombre de FútbolFantasy normalitzat.
2. Si no hi ha candidats: retornar sense coincidència.
3. Si hi ha exactament un candidat: retornar-lo immediatament. **No exigir ni equip ni preu.**
4. Si hi ha múltiples candidats: filtrar pel nom d'equip normalitzat (tenint en compte els àlies).
5. Si després del filtre d'equip queda exactament un candidat: retornar-lo.
6. Si encara hi ha més d'un candidat: filtrar pel valor de mercat exacte.
7. Si queda un únic candidat: retornar-lo. Si en qualsevol desempat queden zero candidats o al final en queden més d'un, retornar sense coincidència i registrar el motiu. No triar arbitràriament el primer.

El preu pot variar entre actualitzacions de les fonts i els equips poden canviar a causa de fitxatges. Per això no han de bloquejar una coincidència única inicial de blogTag.

### Normalització

- Convertir a minúscules invariants.
- Eliminar accents/diacrítics (Unicode FormD).
- Eliminar espais, guions i puntuació.
- Rebutjar claus buides o null.
- Aplicar la mateixa funció a les dos fonts.

Exemples:

| Entrada | Clau normalitzada |
|---|---|
| Kang-In Lee | kanginlee |
| kang-in-lee | kanginlee |
| marc cucurella | marccucurella |
| marc-cucurella | marccucurella |
| julen-agirrezabala | julenagirrezabala |
| Atlético | atletico |

Exemple de referència C# (adaptar al target framework i als DTOs del repositori):

```csharp
using System.Text;
using System.Linq;

private static string Normalize(string? value)
{
    if (string.IsNullOrWhiteSpace(value))
        return string.Empty;

    var decomposed = value.Normalize(NormalizationForm.FormD);
    return new string(decomposed.Where(char.IsLetterOrDigit).ToArray())
        .ToLowerInvariant();
}

private static string NormalizeClub(string? value)
{
    var key = Normalize(value);
    return key switch
    {
        "rayovallecano" => "rayo",
        _ => key
    };
}

public static FutbolFantasyPlayer? MatchPlayer(
    ComunioPlayer player,
    IEnumerable<FutbolFantasyPlayer> predictions)
{
    var key = Normalize(player.BlogTag);

    if (key.Length == 0)
        return null;

    var candidates = predictions
        .Where(p => Normalize(p.Name) == key)
        .ToList();

    if (candidates.Count <= 1)
        return candidates.SingleOrDefault();

    var club = NormalizeClub(player.Club?.Name);
    if (club.Length == 0)
        return null;

    candidates = candidates
        .Where(p => NormalizeClub(p.TeamName) == club)
        .ToList();

    if (candidates.Count <= 1)
        return candidates.SingleOrDefault();

    candidates = candidates
        .Where(p => p.MarketValue == player.Price)
        .ToList();

    return candidates.Count == 1 ? candidates[0] : null;
}
```

El codi mostra la lògica, no una implementació que s'haja compilat amb el repositori real. Per a enriquir molts jugadors, preindexar les prediccions amb un Lookup o Dictionary de clau normalitzada a llista de candidats, en lloc de recórrer la col·lecció completa repetidament.

No cal una taula manual PlayerMapping o ClubMapping en la primera versió. Si es vol persistir mappings en el futur, fer-ho com a optimització, no com a requisit funcional.

## 6. Parser i arquitectura

### Model de referència

```csharp
public sealed record FutbolFantasyPlayer(
    int Id,
    string Name,
    int? TeamId,
    string TeamName,
    string? Position,
    long? MarketValue,
    int? StartingProbability,
    int? Matchday,
    DateTimeOffset RetrievedAt
);
```

### Components suggerits

- **Client de FútbolFantasy:** descarrega l'HTML amb HttpClient i aplica timeout/cancel·lació.
- **Parser HTML:** funció pura que rep HTML i retorna una col·lecció de futbolistes tipada.
- **Matcher:** lògica de normalització i desempat, independent de la xarxa.
- **Servici d'enriquiment:** obté la llista de Comunio, consulta la font una sola vegada (o reutilitza la memòria cau) i associa cada predicció.
- **UI:** mostra la probabilitat per jugador, la jornada i, si escau, l'hora de recuperació de les dades.

Usar HtmlAgilityPack o AngleSharp si és coherent amb l'arquitectura existent. No requerir Playwright ni Selenium si amb un HttpClient és suficient. Si el frontend és una PWA a GitHub Pages, no assumir que el navegador permetrà un fetch cross-origin: la consulta al proveïdor s'hauria d'executar des d'un backend autoritzat si CORS no ho permet. No exposar claus o tokens privats en el frontend.

Amb HtmlAgilityPack, els XPath equivalents poden construir-se així:

```csharp
var rows = doc.DocumentNode.SelectNodes(
    "//tr[@data-id and @data-nombre and " +
    "contains(concat(' ', normalize-space(@class), ' '), " +
    "' elemento_jugador ')]");

var probabilityNode = row.SelectSingleNode(
    ".//span[contains(concat(' ', normalize-space(@class), ' '), " +
    "' probabilidad-widget ')]");
```

Usar el mateix patró de tokens de classe per a player-equipo i rival-context-row. Parsejar números amb TryParse i cultura invariant, desescapar les entitats HTML quan corresponga, i gestionar files incompletes. Si no es troba cap fila vàlida, considerar-ho un error de font/parser, no una resposta correcta amb zero jugadors. No sobreescriure dades vàlides amb una resposta buida o un error temporal.

### Memòria cau i errors

- No consultar FútbolFantasy una vegada per jugador ni per renderització.
- Compartir una única instantània per jornada entre totes les consultes; TTL configurable (inicialment 15–30 minuts, condicionat als límits i l'autorització del proveïdor).
- Evitar descàrregues simultànies duplicades.
- En cas d'error HTTP, timeout, bloqueig o canvi de l'estructura, continuar mostrant l'alineació de Comunio; indicar predicció no disponible o dades antigues.
- En invalidar o actualitzar la jornada, no mesclar prediccions de jornades distintes.
- Distingir 0% explícit, camp absent, coincidència ambigua i error de la font.
- Registrar diagnòstics agregats (nombre de files, matches, no matches i ambigus). No incloure tokens, cookies ni credencials dels usuaris als logs.

## 7. Contracte de sortida i presentació

Exemple orientatiu de resposta enriquida per a un jugador (dades reals de la mostra):

```json
{
  "playerId": 3140,
  "name": "Agirrezabala",
  "futbolFantasyId": 9213,
  "startingProbability": 95,
  "predictionMatchday": 17,
  "predictionSource": "FutbolFantasy"
}
```

Mostrar un guió o «No disponible» quan la predicció siga null. El 0% s'ha de mostrar com a tal. Les prediccions són estimacions de la pròxima jornada, no alineacions oficials.

L'estil, l'endpoint de l'aplicació, la forma de cachejar i la ubicació exacta de la UI s'han d'adaptar al projecte. No canviar l'alineació de l'usuari automàticament: l'objectiu inicial és només informatiu.

## 8. Proves i criteris d'acceptació

Crea proves unitàries amb fixtures HTML reduïdes, sense dependre d'una web externa en cada execució.

- Els sis casos reals de la secció 4 han de retornar l'ID FF i percentatge esperats.
- Cucurella i Agirrezabala han de casar-se per blogTag encara que el camp name siga abreujat.
- Una coincidència única per blogTag s'ha d'acceptar encara que l'equip o el preu no coincidisquen.
- Amb dos jugadors amb la mateixa clau, el nom d'equip ha de resoldre el desempat si deixa un únic candidat.
- L'àlies Rayo Vallecano / Rayo ha de funcionar.
- Si l'equip deixa encara múltiples candidats, aplicar el valor de mercat.
- Si no queda cap candidat o l'ambigüitat persistix, no assignar cap predicció arbitrària.
- BlogTag buit o null no ha de coincidir automàticament amb un altre valor buit.
- Verificar accents, majúscules, espais, guions i puntuació.
- Una probabilitat de 0% s'ha de conservar; una probabilitat absent o fora de rang ha de retornar null.
- Fer una prova d'integració manual o controlada per confirmar si un GET retorna tota la taula sense JavaScript i que els selectors funcionen en l'HTML inicial.
- Comprovar que una consulta amb diversos jugadors no genera múltiples peticions a FútbolFantasy.
- Si la font falla, la plantilla de Comunio continua disponible.
- Executar les proves existents i el build abans d'entregar. Documentar qualsevol limitació.

## 9. Fonts, limitacions i permís d'ús

- Mercat de Comunio: https://www.futbolfantasy.com/analytics/comunio/mercado
- Guia de prediccions: https://www.futbolfantasy.com/futbolfantasy/guia-de-iniciacion-para-entender-a-la-perfeccion-las-posibles-alineaciones
- Avís legal: https://www.futbolfantasy.com/aviso-legal
- Contacte: admin@futbolfantasy.com
- Evidència dels IDs/percentatges: inspecció directa de les files i atributs del DOM el 18/12/2026, comparats amb els JSON de l'usuari. No són IDs ni prediccions inventades.

No s'ha identificat una API pública documentada de FútbolFantasy. La web és una font externa no contractual: els selectors poden canviar. El fet que la pàgina siga pública no implica autorització per a extracció automatitzada o redistribució. Revisar les condicions i sol·licitar permís abans d'automatitzar o reutilitzar dades, especialment si l'aplicació es publica o monetitza. Respectar límits i controls d'accés.

## 10. Resum de la tasca per a Codex

Implementar, dins de l'arquitectura actual de ComunioAdminTools, un mecanisme de consulta i parsing de FútbolFantasy que enriquisca els jugadors de Comunio amb el percentatge de titularitat per jornada.

Prioritat estricta del matching: **blogTag normalitzat → només si hi ha més d'una coincidència, equip → només si continua havent-hi més d'una, valor de mercat**. Una coincidència única pel blogTag finalitza immediatament el matching.

No fer JOIN per IDs externs, no fer una consulta per jugador, no confondre null amb zero i no afegir IA ni una nova base de dades només per a resoldre esta funcionalitat. Adapta els noms de classes, la UI i la integració a l'estructura real del repositori. Retorna un resum dels canvis, com provar-los i els punts pendents que no s'hagen pogut verificar.
