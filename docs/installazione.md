# Installare MEDIA e DRIVE

*[In English](install.md)*

Due app a tutto schermo per l'autoradio Uconnect da 5 pollici dell'Alfa Romeo Giulietta. **MEDIA** mostra la musica del telefono via Bluetooth, **DRIVE** mostra i dati
dell'auto: turbo, accelerazioni, potenza, temperatura dell'acqua, viaggi e tempi 0-100. Radio, telefono e schermate originali restano come sono.

> **Il file da scaricare non c'è ancora.** La chiavetta è stata provata su un'autoradio simulata. Comparirà tra le
> [Releases](https://github.com/sl-ee-p/vp2-uconnect/releases) quando sarà stata provata anche in auto.

## Funziona sulla mia auto?

È stato provato su **una sola auto**: Giulietta del 2016, 1.6 JTDm con cambio TCT, autoradio da 5 pollici senza navigatore, software 12.00.24.01.

- **Serve Uconnect LIVE.** Premi APPS: se c'è il pulsante Uconnect LIVE, sei a posto. Se manca, l'installazione si ferma e non cambia niente.
- **Altre Giulietta** con la stessa autoradio dovrebbero andare bene. I numeri di DRIVE sono stati verificati solo sul 1.6 diesel: con un altro motore turbo, potenza e consumi
  potrebbero non essere giusti.
- **Altre auto** con un Uconnect da 5 pollici degli stessi anni possono avere un'autoradio molto simile, ma nessuno ha ancora provato. Lì DRIVE potrebbe non mostrare niente, o numeri sbagliati.

## Preparare la chiavetta

Serve una chiavetta USB che si possa cancellare, formattata in FAT32. Windows propone FAT32 per le chiavette fino a 32 GB (tasto destro sulla chiavetta, Formatta).

Estrai `vp2-usb-install.zip` sulla chiavetta vuota. Deve risultare così:

```
AutoLaunch/
LICENSE.txt
READ ME - LEGGIMI.txt
```

L'errore tipico è una cartella di troppo, per esempio `vp2-usb-install/AutoLaunch`: l'autoradio guarda solo in cima alla chiavetta. I file `.exe` sono per l'autoradio,
non aprirli sul computer.

## In auto

1. Parcheggia. Quadro acceso, il motore può restare spento. Autoradio accesa.
2. Inserisci la chiavetta nella presa USB dell'auto. Può darsi che si apra la schermata dei media originale: è normale.
3. Aspetta fino a cinque minuti senza togliere la chiavetta. Se l'autoradio è appena stata accesa, l'installazione aspetta che lo sia da tre minuti.
4. L'autoradio si riavvia da sola, una volta.
5. Premi APPS: ci sono MEDIA e DRIVE. Togli la chiavetta.

La prima apertura richiede qualche secondo. Uconnect LIVE e MEDIA non stanno aperte insieme: aprendo l'una si chiude l'altra.

**Per aggiornare** usa allo stesso modo il file più recente: l'autoradio non si riavvia, basta riaprire le app da APPS.
**Per togliere tutto** usa `vp2-usb-remove.zip`: dopo il riavvio le due app non ci sono più, né i loro file.
**Si perdono anche i viaggi e i tempi salvati in DRIVE** e il suo diario dell'usura (una riga per viaggio con batteria, riscaldamento e velocità delle ruote; non esce mai da solo dall'autoradio). Con un aggiornamento restano.

**I brani salvati** toccando il titolo in MEDIA si portano via con una delle due chiavette, anche quando non c'è niente da aggiornare: dopo averla inserita
c'è in cima il file `SONGS - BRANI.txt`, una riga per brano con data, artista e titolo. Chi toglie le app trova lì l'elenco, che dall'autoradio viene cancellato.

## Se qualcosa non va

Guarda la chiavetta al computer: `RESULT.txt` dice che cosa ha fatto l'installazione.

| Che cosa vedi | Che cosa vuol dire |
|---|---|
| `RESULT.txt` non c'è | L'autoradio non ha avviato l'installazione. Controlla che `AutoLaunch` sia in cima alla chiavetta e che sia FAT32, oppure prova un'altra chiavetta |
| «manca Uconnect LIVE» | Le app ne hanno bisogno. Non è stato cambiato niente |
| «non è come quella su cui l'abbiamo provata» | L'installazione ha trovato qualcosa che non conosce e si è fermata. Non è stato cambiato niente |
| «l'app non si chiude» | Spegni e riaccendi l'autoradio e riprova |
| «qualcosa è andato storto» | Un passaggio non è riuscito. Alla prima installazione, quello che era stato copiato viene tolto |

Se non ne vieni a capo, [apri una segnalazione](https://github.com/sl-ee-p/vp2-uconnect/issues) e allega la cartella `AutoLaunch/LOG` della chiavetta.

## Da sapere

- È un progetto privato, non fatto né approvato da Alfa Romeo, Stellantis o Continental. Lo usi a tuo rischio.
- Non è un aggiornamento del firmware e non sostituisce nessun file originale. DRIVE **legge** soltanto i dati dell'auto, non invia niente.
- Se una modifica impedisse all'autoradio di accendersi, non conosciamo un modo per rimediare senza aprirla. Finora non è successo; durante lo sviluppo l'autoradio si è però riavviata o spenta due volte da sola mentre girava un nostro programma di prova, e poi ha ripreso a funzionare normalmente.
- Il messaggio originale del selettore DNA copre la nostra animazione. Si spegne nelle impostazioni dell'autoradio, in fondo all'elenco: «Messaggi DNA».

Come si usa MEDIA, schermata per schermata: [guida a VP2Media](62-guida-vp2media.md).
