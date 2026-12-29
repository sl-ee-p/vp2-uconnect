# 62 — Guida a VP2Media

*VP2Media è la nostra app a schermo intero per l'autoradio della Giulietta: mostra la musica in riproduzione da chiavetta USB o Bluetooth
e, più avanti, la radio. Le schermate di serie restano al loro posto: i tasti MEDIA e RADIO portano sempre lì.*

**A che punto siamo (25 dicembre 2026):** l'app è installata sull'autoradio e si apre dal menu **APPS → MEDIA**. Le parti segnate **«più avanti»**
sono già costruite, e si accendono una alla volta dopo le prove in auto. Per vederla tutta in movimento: aprire nel browser
[`media/demo/vp2media-demo.html`](../media/demo/vp2media-demo.html).

## La schermata del brano

| Di notte | Di giorno |
|---|---|
| ![Titolo, artista e album](../media/mockup/out/screens/track_ctl_4_it_night.png) | ![Lo stesso di giorno, in pausa](../media/mockup/out/screens/track_ctl_2_it_day.png) |

- **Al centro** il titolo, e sotto l'artista e l'album. Un titolo lungo va su due righe; allora sotto resta solo l'artista.
- **In alto** a sinistra da dove arriva la musica («USB» o «Bluetooth»), a destra l'ora e, con la chiavetta, il numero del brano, per esempio
  «1 di 4».
- **In basso** i minuti trascorsi a sinistra e quelli che mancano a destra. L'anello attorno al tasto centrale si riempie man mano che la canzone
  avanza. In pausa compare «In pausa», a riproduzione ferma «Fermo».
- **I pulsanti** mettono in pausa e fanno ripartire la musica, e passano al brano prima o dopo. «Indietro» lo decide il telefono: di solito il
  primo tocco riporta all'inizio della canzone, il secondo a quella prima.

Se il titolo non c'è, al suo posto sta il numero del brano, in grande.

**Quando cambia la canzone** il titolo di prima resta finché non arriva quello nuovo, di solito meno di un secondo; i minuti sono già quelli della
canzone nuova.

**Appena si apre l'app** si vede l'ultima canzone ascoltata via Bluetooth, anche dopo aver spento l'autoradio, con i pulsanti in grigio e senza minuti.
Quando la musica riparte si accendono i pulsanti e tornano i minuti; se il telefono è passato a un'altra canzone, il titolo si corregge da solo.

**Negli angoli in basso** *(dalla versione 0.21, da un minuto e mezzo dopo l'accensione)* a sinistra la temperatura dell'acqua del motore, azzurra finché il motore è freddo; a destra la modalità del selettore DNA. **Girando il selettore** parte
un'animazione a tutto schermo di tre secondi; toccandola si chiude subito.

![Acqua e DNA negli angoli](../media/mockup/out/screens/car_2_it_night.png)

**Salvare una canzone** *(dalla versione 0.22)*: basta toccare il titolo. Compare per un attimo «Brano salvato». L'elenco, con data, artista e titolo, si porta via con la chiavetta di installazione
([come](installazione.md)).

**In retromarcia** *(dalla versione 0.22, solo se l'auto ha i sensori posteriori)* al posto della canzone appare l'auto vista da dietro, e una striscia di luce si avvicina al paraurti man mano che si avvicina l'ostacolo, a sinistra e a destra
separatamente. Toccando lo schermo si chiude fino alla retromarcia successiva. È un aiuto in più: contano gli specchietti e il segnale acustico dell'auto. La distanza in metri l'auto non la dice.

![Il radar di parcheggio, di notte e di giorno](assets/parking-radar.png)

**Quando si scende** la musica del telefono va in pausa da sola: quando si apre la porta del guidatore, o quando si spegne il motore con il cambio in P.

## Bluetooth

**Basta aprire l'app:** passa al Bluetooth da sola, senza premere prima MEDIA, e l'autoradio fa ripartire la musica del telefono. Ci vogliono
pochi secondi. Se il telefono non è ancora collegato l'app lo aspetta per due minuti, e intanto la radio continua. Se dalla chiavetta sta già suonando un brano, resta la chiavetta. Se poi si torna alla radio, l'app non insiste.

Titolo, artista e album arrivano dal telefono; la copertina no, l'autoradio non la riceve. Se il telefono non manda il titolo si legge
«Musica dal telefono». Se è collegato ma non suona: «Bluetooth connesso», e basta avviare la musica dal telefono.

**Uconnect LIVE e la nostra app non stanno aperte insieme:** aprendo l'una, l'autoradio chiude l'altra. Passare da LIVE alla nostra richiede circa dieci
secondi; tornarci mentre è ancora aperta, meno di due.

## Radio

Oggi, con la radio accesa, l'app dice soltanto «È attiva la radio». *Più avanti* avrà la sua schermata:

![Schermata della radio](../media/mockup/out/screens/radio_station_it_night.png)

- A sinistra la frequenza; accanto a «FM» o «AM», a destra, le tacche del segnale.
- Il nome della stazione e il testo che trasmette. Se è lungo scorre in su una riga alla volta. Sotto, il genere del programma.
- In basso le prime quattro stazioni memorizzate; quella che si sta ascoltando è sottolineata. Un trattino è un posto libero.
- Durante la ricerca: «Sintonizzazione…». Se la stazione non trasmette il nome, come in AM: «Nessun nome stazione».

## I messaggi, e che cosa fare

| Messaggio | Che cosa significa | Che cosa fare |
|---|---|---|
| «Lettura in corso…» | L'app è appena partita e non conosce ancora nessuna canzone, o la chiavetta viene letta; con molti brani ci vuole un po' | Aspettare |
| «Nessuna musica da USB» | Dopo mezzo minuto di lettura non è arrivato nessun brano | Toccare lo schermo per passare al Bluetooth |
| «Nessun file multimediale trovato» | Sulla chiavetta non c'è musica che l'autoradio sappia leggere | Copiarci dei brani |
| «Dispositivo USB rimosso» | La chiavetta è stata tolta o non risponde più | Inserirla di nuovo |
| «Bluetooth connesso» | Il telefono è collegato, ma non sta suonando | Avviare la musica sul telefono |
| «Bluetooth disconnesso» | Il telefono si è scollegato | Ricollegarlo |
| «È attiva la radio» | Sta suonando la radio, non USB o Bluetooth | Toccare lo schermo per passare al Bluetooth |
| «La musica non è in riproduzione» | Suona un'altra sorgente | Toccare lo schermo per passare al Bluetooth |
| «Servizio media non disponibile» | L'autoradio non risponde all'app da qualche secondo | Premere MEDIA per la schermata di serie; l'app riprova da sola |
| «Radio non disponibile» *(più avanti)* | Il sintonizzatore non risponde all'app | Premere RADIO per la schermata di serie |

Se sotto il messaggio si legge «Collega il telefono per il Bluetooth», nessun telefono è collegato: toccare lo schermo non serve, bisogna
collegare il telefono.

## Giorno e notte

Lo sfondo è chiaro di giorno e scuro dopo il tramonto. L'app calcola alba e tramonto dall'ora e dalla data dell'autoradio: se il tema è sbagliato, controllare per prima cosa la **data**. *Dalla versione 0.22* diventa scuro
anche di giorno quando si accendono gli anabbaglianti, per esempio in galleria.

## Che cosa l'app non fa

Non cambia volume o suono, la sorgente solo per passare al Bluetooth. Dell'auto legge soltanto: acqua, DNA, retromarcia e sensori, cambio, anabbaglianti, porta del guidatore e motore; non le manda niente. All'accensione l'autoradio può
prepararla dietro le quinte, ma finché non la si apre non fa niente. I tasti MEDIA e RADIO
dell'autoradio riportano sempre alle schermate di serie.
