# 62 — Guida a VP2Media

*VP2Media è la nostra app a schermo intero per l'autoradio della Giulietta: mostra la musica in riproduzione da chiavetta USB o Bluetooth
e, più avanti, la radio. Le schermate di serie restano al loro posto: i tasti MEDIA e RADIO portano sempre lì.*

**A che punto siamo (25 dicembre 2026):** l'app è pronta e provata fuori dall'auto, ma sull'autoradio non è ancora mai partita. Quello che
segue vale per la prima versione che ci andrà. Le parti segnate **«più avanti»** sono già costruite, e si accendono una alla volta dopo le
prove in auto. Per vederla tutta in movimento: aprire nel browser [`media/demo/vp2media-demo.html`](../media/demo/vp2media-demo.html).

## La schermata del brano

| Oggi, con la chiavetta USB | Più avanti, con titoli e copertine |
|---|---|
| ![Quadrante con il numero del brano](../media/mockup/out/screens/track_it_day.png) | ![Titolo, artista, album e colore dell'album](../media/mockup/out/screens/track_ctl_6_it_day.png) |

- **Il quadrante** a sinistra mostra il numero del brano. I puntini attorno si accendono man mano che la canzone avanza: a metà canzone ne è
  accesa metà.
- **In alto:** da dove arriva la musica («USB» o «Bluetooth»). Le tre barrette accanto si muovono solo mentre la musica suona. A destra il
  numero del brano sul totale, per esempio «1 di 4». Al centro l'ora.
- **In basso:** la barra del tempo, i minuti trascorsi a sinistra e quelli che mancano a destra. In pausa compare «In pausa», a riproduzione
  ferma «Fermo».
- **I pulsanti** sono grigi e per ora non fanno niente. Per cambiare brano si usano i comandi di sempre.

*Più avanti* il quadrante lascia il posto alla copertina dell'album, o a una calandra se la copertina non c'è, e compaiono titolo, artista e
album. Ogni album ha il suo colore, sempre lo stesso; il rosso significa «album sconosciuto».

**Quando cambia la canzone** il vecchio titolo sparisce subito: l'app non mostra mai il titolo di prima al posto di quello nuovo. Per un momento
si vedono tre puntini, poi arriva il titolo giusto. Se si saltano più brani di fila ci vogliono circa quattro secondi.

## Bluetooth

Finché i titoli non sono attivi si legge «Musica dal telefono», con i tempi se il telefono li invia. Se il telefono è collegato ma non suona:
«Bluetooth connesso», e basta avviare la musica dal telefono.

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
| «Lettura in corso…» | L'app è appena partita e sta chiedendo che cosa suona | Aspettare un attimo |
| «Lettura della chiavetta USB…» | La chiavetta viene letta; con molti brani ci vuole un po' | Aspettare |
| «Nessun file multimediale trovato» | Sulla chiavetta non c'è musica che l'autoradio sappia leggere | Copiarci dei brani |
| «Dispositivo USB rimosso» | La chiavetta è stata tolta o non risponde più | Inserirla di nuovo |
| «Bluetooth connesso» | Il telefono è collegato, ma non sta suonando | Avviare la musica sul telefono |
| «Bluetooth disconnesso» | Il telefono si è scollegato | Ricollegarlo |
| «È attiva la radio» | Sta suonando la radio, non USB o Bluetooth | Premere MEDIA per tornare alla musica |
| «La musica non è in riproduzione» | Suona un'altra sorgente | Premere MEDIA |
| «Servizio media non disponibile» | L'autoradio non risponde all'app da qualche secondo | Premere MEDIA per la schermata di serie; l'app riprova da sola |
| «Radio non disponibile» *(più avanti)* | Il sintonizzatore non risponde all'app | Premere RADIO per la schermata di serie |

## Giorno e notte

Lo sfondo è chiaro di giorno e scuro dopo il tramonto. L'autoradio non dice alle app se i fari sono accesi, perciò l'app calcola alba e tramonto
dall'ora e dalla data dell'autoradio. Se il tema è sbagliato, controllare per prima cosa la **data**. In galleria o in garage di giorno lo sfondo resta
chiaro.

Dopo molti album di fila (circa cinque colori diversi) i nuovi compaiono in rosso: serve a non riempire la memoria dell'autoradio. Uscendo
dall'app e rientrando tornano i colori.

## Che cosa l'app non fa

Non cambia volume, sorgente o suono, non tocca niente dell'auto e non parte da sola. Una volta installata si aprirà dal menu APPS, e i tasti
dell'autoradio (MEDIA, RADIO…) dovrebbero riportare alle schermate di serie: è una delle prime cose da verificare in auto.
