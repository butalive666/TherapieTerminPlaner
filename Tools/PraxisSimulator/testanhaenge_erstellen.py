#!/usr/bin/env python3
import argparse
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont
from reportlab.lib import colors
from reportlab.lib.pagesizes import A4
from reportlab.pdfgen import canvas


DOCUMENTS = (
    ("Anamnesebogen.pdf", "Anamnesebogen", "#17685F", (
        ("Kontakt", "Name oder Testkennung", "Bevorzugter Rückrufzeitraum"),
        ("Vorbereitung", "Was möchten Sie beim Gespräch ansprechen?",
         "Gibt es Unterlagen, die Sie erwähnen möchten?"),
    )),
    ("Information-zum-Erstgespraech.pdf", "Information zum Erstgespräch", "#1D5A83", (
        ("Ablauf", "Für das Testgespräch sind 30 Minuten vorgesehen.",
         "Zum Einstieg besprechen wir Ihre Fragen und den weiteren Ablauf."),
        ("Vorbereitung", "Notieren Sie gerne vorab die Themen, die Ihnen wichtig sind.",
         "Vorhandene Unterlagen können Sie zum Gespräch mitbringen."),
    )),
    ("Checkliste-Unterlagen.pdf", "Checkliste Unterlagen", "#654382", (
        ("Vor dem Termin prüfen", "Auf Wunsch eine Liste eigener Fragen vorbereiten.",
         "Vorhandene Unterlagen und Kopien zusammensuchen."),
        ("Zum Termin mitbringen", "Terminzeit und Treffpunkt bereithalten.",
         "Bei einem Videotermin den Einladungslink prüfen."),
    )),
    ("Wegbeschreibung.pdf", "Wegbeschreibung", "#854A30", (
        ("Fiktiver Standort", "Testweg 4, 00000 Musterstadt",
         "Beispieleingang im Erdgeschoss, links neben dem Innenhof."),
        ("Anreise im Testfall", "Haltestelle Musterplatz, Ausgang Richtung Testweg.",
         "Vom Beispielparkplatz dem Hinweisschild zum Eingang folgen."),
    )),
)

SIGNATURES = (
    ("Testsignatur-Praxis.jpg", "P", "Fiktive Praxis", "Beispiel für eine HTML-Signatur", "#17685F"),
    ("Testsignatur-Team.jpg", "T", "Fiktives Praxisteam", "Zweites Signaturmotiv für Mailtests", "#654382"),
)


def create_pdf(path, title, accent, sections):
    accent = colors.HexColor(accent)
    ink = colors.HexColor("#183143")
    muted = colors.HexColor("#516675")
    divider = colors.HexColor("#D7E1E6")
    width, height = A4
    pdf = canvas.Canvas(str(path), pagesize=A4, invariant=True, pageCompression=True)
    pdf.setTitle(title)
    pdf.setAuthor("Praxis-Simulator")
    pdf.setFillColor(accent)
    pdf.rect(0, height - 12, width, 12, fill=1, stroke=0)
    pdf.setFont("Helvetica-Bold", 11)
    pdf.drawString(48, height - 62, "PRAXIS-SIMULATOR  /  TESTDOKUMENT")
    pdf.setFillColor(ink)
    pdf.setFont("Helvetica-Bold", 27)
    pdf.drawString(48, height - 112, title)
    pdf.setFillColor(muted)
    pdf.setFont("Helvetica", 12)
    pdf.drawString(48, height - 141, "Fiktive Beilage für einen Test im TherapieTerminPlaner.")

    top = height - 189
    for heading, *lines in sections:
        pdf.setStrokeColor(divider)
        pdf.roundRect(48, top - 109, width - 96, 109, 9, fill=0, stroke=1)
        pdf.setFillColor(accent)
        pdf.setFont("Helvetica-Bold", 14)
        pdf.drawString(66, top - 27, heading)
        pdf.setFillColor(ink)
        pdf.setFont("Helvetica", 12)
        for index, line in enumerate(lines):
            pdf.drawString(66, top - 54 - index * 23, line)
        top -= 127

    pdf.setStrokeColor(divider)
    pdf.line(48, 71, width - 48, 71)
    pdf.setFillColor(muted)
    pdf.setFont("Helvetica", 10)
    pdf.drawString(48, 51, "Entwicklungsdaten. Bitte keine persönlichen Angaben eintragen.")
    pdf.drawRightString(width - 48, 51, "1 / 1")
    pdf.showPage()
    pdf.save()


def create_signature(path, initial, title, subtitle, accent):
    image = Image.new("RGB", (520, 128), "#F1F5F7")
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((14, 14, 113, 113), radius=16, fill=accent)
    font = lambda size, bold=False: ImageFont.truetype("DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf", size)
    draw.text((64, 64), initial, font=font(42, bold=True), fill="white", anchor="mm")
    draw.text((133, 22), "PRAXIS-SIMULATOR  /  TESTSIGNATUR", font=font(12, bold=True), fill=accent)
    draw.text((133, 44), title, font=font(25, bold=True), fill="#183143")
    draw.text((133, 82), subtitle, font=font(16), fill="#516675")
    image.save(path, format="JPEG", quality=88, optimize=True)


def main():
    parser = argparse.ArgumentParser(description="Vier Beispiel-PDFs und zwei JPG-Signaturen erzeugen.")
    parser.add_argument("--output", type=Path, default=Path(__file__).resolve().parent / "testanhaenge")
    output = parser.parse_args().output
    output.mkdir(parents=True, exist_ok=True)
    for name, title, accent, sections in DOCUMENTS:
        create_pdf(output / name, title, accent, sections)
    for name, initial, title, subtitle, accent in SIGNATURES:
        create_signature(output / name, initial, title, subtitle, accent)
    print(f"4 PDFs und 2 JPGs in {output} erstellt.")


if __name__ == "__main__":
    main()
