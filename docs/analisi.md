# Analisi: portale multi-disciplina per la gestione di campionati

Stato: bozza 1 (17/12/2026). Documento vivo: aggiornare a ogni decisione.

## 1. Obiettivo e contesto

Portale web per gestire campionati e manifestazioni sportive, **multi-disciplina**: regole comuni a tutte le discipline più regole specifiche per sport (punteggi, durata, spareggi). Esiste già una piattaforma realizzata dall'autore **solo per il calcio**: se ne riusa il know-how, schema e logica, per generalizzarla.

Stack: C# / ASP.NET Core, Visual Studio 2026, codice su GitHub. Database non vincolato (accesso tramite EF Core).

## 2. Architettura generale

- **Backend**: API REST ASP.NET Core, livelli separati (Dominio, Applicazione, Infrastruttura, API).
- **Frontend**: applicazione separata che consuma l'API (tecnologia da scegliere dopo l'analisi: Blazor, React o Angular).
- API versionate fin dall'inizio.
- Eventi di dominio (partita conclusa, referto inviato, ecc.) per aggiungere notifiche, statistiche e integrazioni senza toccare il nucleo.
- Audit log di tutte le operazioni sensibili (utenti esterni coinvolti).
- Apertura a sviluppi futuri: ruoli personalizzabili, regole configurabili, import multi-sorgente.

## 3. Struttura organizzativa

```
Comitato (collettore per zona geografica, organizza campionati)
  └── ASD (affiliata a UN SOLO Comitato)
        └── Tessera (legata a una Persona, un'ASD, una stagione)
Persona (anagrafica, a monte; può avere più tessere in più ASD)
```

- **Tenant = Comitato.** Confine di isolamento dei dati.
- I campionati e le manifestazioni sono organizzati dai Comitati; vi partecipano **squadre** delle ASD affiliate, oppure **tesserati** per gli sport individuali.
- Una ASD è affiliata a un solo Comitato (relazione semplice; storico dei cambi non necessario ora, ma tenere la relazione in un punto solo per poterlo aggiungere).

## 4. Anagrafica e chiavi

Persona e Tessera sono distinte. Una persona può avere più tessere (più ASD, e probabilmente più discipline).

```
Comitato   (Id, Codice UNIQUE, Nome, Zona, ...)
Asd        (Id, Codice UNIQUE, ComitatoId FK, Nome, ...)
Persona    (Id, CodiceFiscale UNIQUE filtrato su non-null, Cognome, Nome, DataNascita, ...)
Tessera    (Id, Numero UNIQUE, PersonaId FK, AsdId FK, ComitatoId, StagioneId FK, Stato, DataEmissione, Scadenza, ...)
```

Regole sulle chiavi:

- **Chiave primaria tecnica** (GUID, preferibilmente ordinato, `Guid.CreateVersion7()` da .NET 9) su ogni entità.
- **Codici di business come chiavi alternative con vincolo di unicità**: codice Comitato, codice ASD, numero tessera, codice fiscale.
- Le relazioni usano la chiave tecnica, non i codici (i codici restano correggibili senza propagazione).
- **Negli URL e nelle API pubbliche si usa il GUID**, mai codice fiscale o numero tessera (dati personali).
- **Codice fiscale**: unico sulla Persona, ma può mancare (stranieri, minori). Normalizzare in maiuscolo senza spazi; validatore nel dominio (formato, carattere di controllo, coerenza con data di nascita e sesso).
- **Numero tessera**: univoco globale, progressivo, non si azzera tra ASD. Ogni stagione genera nuove tessere con nuovo numero, collegate alla persona.
- `ComitatoId` denormalizzato sulla Tessera per filtrare per tenant senza join; imporre per vincolo che coincida con quello dell'ASD.
- **Persona è un dato di piattaforma** (non di un tenant): può avere tessere in Comitati diversi. Un Comitato la vede tramite le tessere nel suo ambito (regola di visibilità esplicita).

## 5. Tessere: dati importati, sola lettura

Le tessere provengono da un **programma di tesseramento esterno**. Il portale le consuma in sola lettura.

- Persone, ASD, Comitati e tessere sono nel nostro database come **copia di lettura** aggiornata da una sincronizzazione.
- Nessuna schermata del portale le modifica.
- Dati nostri (ruoli, designazioni, preferenze) stanno in tabelle separate che puntano a Persona/Tessera con la chiave tecnica, così la risincronizzazione non li sovrascrive.
- Stati tessera (annullata, sospesa, scaduta): non si cancella, si marca lo stato.

## 6. Sport e discipline

Ad ogni tessera sono associati uno o più **codici di disciplina** (es. `12A` calcio a 11, `12B` calcio a 7, `D<n>` pallacanestro o pallavolo). Non è certo se una persona in più discipline abbia più tessere o una tessera con più codici: il modello lo rende irrilevante.

```
Sport             (Id, Nome)
Disciplina        (Id, Codice UNIQUE, Nome, SportId FK, ...)
TesseraDisciplina (TesseraId, DisciplinaId)
```

- Regole comuni a livello di **Sport**; eccezioni a livello di **Disciplina**; eventuale override per **Campionato**.
- Un Campionato è per una disciplina. Iscrizioni e liste gara richiedono una tessera valida nella stagione con quel codice disciplina.

## 7. Utenti, ruoli e permessi

- **Persona e account separati**: l'account (login) è opzionale e collegato alla persona.
- **Assegnazioni di ruolo con ambito**: `(UserId, RoleId, ScopeType, ScopeId)`. Catena di ambiti: Piattaforma → Comitato → ASD → Squadra; e Comitato → Campionato → Partita.
- **Permessi granulari** controllati nel codice (es. `Match.EnterResult`); i ruoli sono insiemi di permessi, personalizzabili per tenant.
- Autorizzazione basata su risorsa (policy ASP.NET Core): "può questo utente fare X su questa risorsa?".
- Ruoli previsti: amministratore di sistema (ambito piattaforma), amministratore di Comitato, responsabile ASD, arbitro (assegnazione con ambito partita, eventualmente con scadenza), altri ruoli non legati alle società.
- Utenti esterni (arbitri, responsabili ASD) accedono per operazioni specifiche.
- Autenticazione: OIDC/JWT dietro un'astrazione; si parte con ASP.NET Core Identity, con possibilità di passare a un provider esterno (MFA, federazione). Il tenant attivo si sceglie in sessione se l'utente appartiene a più Comitati.

## 8. Multi-tenancy

- Database unico con `TenantId` (Comitato) e **filtri globali EF Core**; tenant risolto da `ITenantContext`.
- Le letture trasversali (classifiche pubbliche, calendari, referti tra Comitati) passano da query esplicite con regole di visibilità, non dal filtro automatico.
- Distinguere **proprietà del dato** (chi lo modifica) da **visibilità** (chi lo legge).

## 9. Import multi-sorgente

Oggi sincronizzazione via API; possibile necessità futura di import da CSV o Excel.

```
Sorgente (API | CSV | Excel) -> Adapter -> Modello di import neutro -> Validazione -> Upsert idempotente -> Report
```

- Interfaccia `ITesseramentoSource` con adapter per ogni sorgente.
- Mappatura colonne come configurazione (profili salvati), non nel codice.
- Validazione prima della scrittura; righe errate in un report, le valide passano.
- Upsert idempotente sulle chiavi di business.
- Tracciamento: `ImportRun` e `ImportRowError`.
- Anteprima (dry run) per i file caricati a mano.
- Import completo vs incrementale: non rilevare "scomparse" in un import parziale.
- Regola di precedenza tra sorgenti (`SourceTimestamp`).
- Ambito dei permessi verificato sul contenuto del file, non solo sull'utente.
- Esecuzione in background con avanzamento consultabile.
- Librerie possibili: CsvHelper; ClosedXML o EPPlus (verificare licenza).

## 10. Competizioni e regole (DA ANALIZZARE)

Da definire a partire dallo schema e dalla logica dell'app calcio esistente:

- formule dei campionati (girone all'italiana, gironi più eliminazione diretta, play-off);
- generazione calendari;
- punteggi e criteri di classifica/spareggio per sport;
- contenuto del referto (marcatori, cartellini, squalifiche);
- distinzione squadra / iscrizione: `Squadra` appartiene a un'ASD, `Iscrizione` lega squadra (o tesserato) a un campionato;
- approccio previsto: **ibrido**, parametri a database per i casi comuni e strategie in codice (`IScoringRule` o simili) per le eccezioni.

## 11. Decisioni prese

| Tema | Decisione |
|---|---|
| Tenant | Comitato |
| ASD | Un solo Comitato |
| Chiavi | GUID tecnico + codici di business UNIQUE |
| Codice fiscale | Unico sulla Persona, mai come PK, nullable |
| Tessera | Nuova a ogni stagione; numero progressivo globale |
| Tessere | Sola lettura, importate da sistema esterno |
| Import | Multi-sorgente (API, CSV, Excel) dietro interfaccia |
| Permessi | Ruoli con ambito, permessi granulari |
| Architettura | Backend API + frontend separato |

## 12. Questioni aperte

- Numero tessera: generato da sequence o da tabella contatore? (non rilevante se le tessere sono solo importate: va solo letto e reso univoco)
- Una persona in più discipline: più tessere o una tessera con più codici?
- Formule dei campionati e criteri di spareggio per sport (vedi sezione 10).
- Scelta tecnologica del frontend.
- Database di destinazione.
- Strategia di hosting e piano di abbonamento agli strumenti AI.

## 13. Prossimi passi

1. Condividere lo schema attuale dell'app calcio (tabelle del nucleo competizioni; senza dati personali reali).
2. Analizzare cosa è generico, cosa è cablato sul calcio e cosa non portarsi dietro.
3. Definire il modello delle competizioni e il motore delle regole.
4. Realizzare il nucleo (anagrafica importata, tenant, ruoli) e poi il primo sport come verifica dell'astrazione, seguito da un secondo sport.

## 14. Come riprendere in una nuova chat

Incollare questo documento all'inizio della conversazione e indicare da quale sezione si riparte (ad esempio: "riprendiamo dalla sezione 10, ecco lo schema dell'app calcio").
