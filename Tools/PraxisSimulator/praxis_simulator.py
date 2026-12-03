#!/usr/bin/env python3
import argparse
import csv
from dataclasses import dataclass
from datetime import datetime, timedelta
from email import policy
from email.headerregistry import Address
from email.message import EmailMessage
from email.parser import BytesHeaderParser, BytesParser
from email.utils import format_datetime
import fcntl
import hashlib
from html import escape
from html.parser import HTMLParser
import imaplib
import json
import os
from pathlib import Path
import random
import re
import secrets
import smtplib
import sqlite3
import subprocess
import sys
import tempfile
import time
from urllib.parse import urlsplit
from zoneinfo import ZoneInfo


HERE = Path(__file__).resolve().parent
SEEKER = "alex.winter@postfach.test"
MAIL_HOST = os.environ.get("TTP_GREENMAIL_HOST") or "127.0.0.1"
TIME_ZONE = ZoneInfo("Europe/Berlin")
TEST_ADDRESS = re.compile(r"[a-z0-9][a-z0-9._-]*@[a-z0-9-]+\.test")
MESSAGE_ID = re.compile(r"<[^<>\s]+@[^<>\s]+>")
DEFAULT_CREDENTIALS = Path.home() / ".config/ttp-praxis-simulator/praxis-passwoerter.json"
SEEKER_PASSWORD = Path.home() / ".config/ttp-greenmail/suchenden-passwort.txt"
MAINTENANCE = "wartung"
ATTACHMENT_FOLDER = HERE / "testanhaenge"
PDF_FILES = ("Anamnesebogen.pdf", "Information-zum-Erstgespraech.pdf", "Checkliste-Unterlagen.pdf", "Wegbeschreibung.pdf")
SIGNATURE_FILES = ("Testsignatur-Praxis.jpg", "Testsignatur-Team.jpg")
ATTACHMENT_MODES = {
    "keine": "Ohne Anhänge",
    "pdf": "PDF-Anhänge",
    "signatur": "HTML-Signatur mit JPG",
    "beides": "PDF-Anhänge und HTML-Signatur mit JPG",
}


@dataclass(frozen=True)
class Scenario:
    blocks: tuple[str, ...]
    statements: tuple[str, ...]
    tasks: tuple[str, ...] = ()
    additions: tuple[str, ...] = ()
    confirmation_channel: str = "Mail"


SCENARIOS = {
    "Absage": Scenario(("absage",), ("Absage",), additions=("absage",)),
    "Absage mit Wiedervorlage": Scenario(
        ("absage_aktuell", "wiedervorlage"), ("Absage", "erneute Kontaktaufnahme"),
        ("Wiedervorlage_pruefen",), ("absage", "wiedervorlage"),
    ),
    "Warteliste": Scenario(
        ("warteliste",), ("Warteliste",), ("Warteliste_nachfragen",), ("warteliste",),
    ),
    "Terminangebot": Scenario(
        ("termin", "termin_bestaetigen"), ("Terminangebot", "Termin bestätigen"),
        ("Termin_bestaetigen",), ("termin",),
    ),
    "Terminangebot mit telefonischer Bestätigung": Scenario(
        ("termin", "termin_bestaetigen_telefon"), ("Terminangebot", "Termin telefonisch bestätigen"),
        ("Termin_bestaetigen",), ("termin",), confirmation_channel="Telefon",
    ),
    "Terminangebot mit Unterlagen": Scenario(
        ("termin", "termin_bestaetigen", "termin_unterlagen"),
        ("Terminangebot", "Termin bestätigen", "Unterlagen erforderlich"),
        ("Termin_bestaetigen", "Unterlagen_senden"), ("termin", "unterlagen"),
    ),
    "Rückfrage": Scenario(
        ("rueckfrage",), ("Rückfrage",), ("Rueckfrage_beantworten",), ("rueckfrage",),
    ),
    "Unterlagen anfordern": Scenario(
        ("unterlagen",), ("Unterlagen erforderlich",), ("Unterlagen_senden",), ("unterlagen",),
    ),
    "Bitte um Anruf": Scenario(
        ("anruf",), ("Telefonische Kontaktaufnahme",), ("Telefonischer_Rueckruf",), ("anruf",),
    ),
    "Anruf und Unterlagen": Scenario(
        ("anruf", "unterlagen"), ("Telefonische Kontaktaufnahme", "Unterlagen erforderlich"),
        ("Telefonischer_Rueckruf", "Unterlagen_senden"), ("anruf", "unterlagen"),
    ),
    "Anruf und freiwillige Unterlagen": Scenario(
        ("anruf", "unterlagen_optional"), ("Telefonische Kontaktaufnahme", "Unterlagen freiwillig"),
        ("Telefonischer_Rueckruf", "Unterlagen_optional"), ("anruf",),
    ),
    "Unterlagen vor Anruf": Scenario(
        ("unterlagen", "anruf_nach_unterlagen"), ("Unterlagen erforderlich", "Anruf nach Eingangsbestätigung"),
        ("Unterlagen_senden", "Anruf_nach_Bestaetigung"), ("unterlagen",),
    ),
    "Eingangsbestätigung": Scenario(("eingang",), ("Eingangsbestätigung",), additions=("eingang",)),
    "Praxis ungeeignet": Scenario(("ungeeignet",), ("Ungeeignet",), additions=("ungeeignet",)),
    "Unklare Antwort": Scenario(
        ("unklar",), ("Unklar",), ("Antwort_pruefen",), ("unklar",),
    ),
    "Keine Antwort": Scenario((), ()),
}
APPOINTMENT_REPLIES = {
    "Termin angenommen": Scenario(("termin_angenommen",), ("Termin verbindlich bestätigt",), additions=("termin_angenommen",)),
    "Termin abgesagt": Scenario(("termin_abgesagt",), ("Terminabsage entgegengenommen",)),
    "Terminangebot abgelaufen": Scenario(("termin_abgelaufen",), ("Angebot abgelaufen",)),
    "Terminzusage klären": Scenario(("termin_klaeren",), ("Rückfrage zur Terminentscheidung",)),
    "Telefonische Bestätigung nötig": Scenario(
        ("termin_telefon_erinnerung",), ("Zusage per Mail erhalten", "Termin telefonisch bestätigen"),
        ("Termin_bestaetigen",), confirmation_channel="Telefon",
    ),
}
APPOINTMENT_OFFERS = tuple(name for name, scenario in SCENARIOS.items()
                           if "Termin_bestaetigen" in scenario.tasks) + ("Ersatztermin angeboten",)
ROUND_ROLES = [(name,) for name in SCENARIOS] + [
    ("Eingangsbestätigung", "Absage mit Wiedervorlage"),
    ("Eingangsbestätigung", "Terminangebot"),
    ("Absage mit Wiedervorlage",),
    ("Warteliste",),
]
TONES = ("foermlich", "freundlich", "sachlich")
LENGTHS = ("kurz", "mittel", "lang")


def attachment_counts(seed, address, mode):
    rng = random.Random(f"{seed}:{address}:{mode}:anhanganzahl")
    pdf_count = rng.randint(1, len(PDF_FILES)) if mode in {"pdf", "beides"} else 0
    jpg_count = rng.randint(1, len(SIGNATURE_FILES)) if mode in {"signatur", "beides"} else 0
    return pdf_count, jpg_count


def describe_attachments(pdf_count, jpg_count):
    parts = []
    if pdf_count:
        parts.append(f"{pdf_count} PDF")
    if jpg_count:
        parts.append(f"{jpg_count} JPG in der HTML-Signatur")
    return " + ".join(parts) or ATTACHMENT_MODES["keine"]


def load_practices(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream, delimiter=";")
        required = {"Name", "Email", "Telefon", "Website", "OpeningHours", "Strasse", "PLZ", "Ort"}
        if not required.issubset(reader.fieldnames or []):
            raise ValueError("In der Rohdaten-CSV fehlen Spalten für Name oder Kontaktdaten.")
        practices = {}
        for row in reader:
            if None in row or any(row[key] is None for key in required):
                raise ValueError(f"CSV-Zeile {reader.line_num} hat eine falsche Anzahl Spalten.")
            address = row["Email"].strip().lower()
            if not TEST_ADDRESS.fullmatch(address) or address == SEEKER or address in practices:
                raise ValueError(f"CSV-Zeile {reader.line_num} benötigt eine eindeutige Praxisadresse unter .test.")
            if not row["Name"].strip():
                raise ValueError(f"CSV-Zeile {reader.line_num} enthält keinen Praxisnamen.")
            website = row["Website"].strip()
            if website and not (urlsplit(website).hostname or "").lower().endswith(".test"):
                raise ValueError(f"CSV-Zeile {reader.line_num} benötigt eine Website unter .test.")
            practices[address] = {key: row[key].strip() for key in required}
            practices[address]["Email"] = address
    if len(practices) != len(ROUND_ROLES):
        raise ValueError(f"Die CSV muss {len(ROUND_ROLES)} Praxen enthalten, gefunden: {len(practices)}.")
    return practices


def import_credentials(practices, target):
    entries = [line.strip().removeprefix("-Dgreenmail.users=") for line in sys.stdin
               if line.startswith("-Dgreenmail.users=")]
    if len(entries) != 1:
        raise ValueError("Die GreenMail-Benutzerliste konnte nicht gelesen werden.")
    passwords = {}
    for entry in entries[0].split(","):
        account, sep, remainder = entry.partition(":")
        password, domain_sep, domain = remainder.rpartition("@")
        address = f"{account}@{domain}".lower()
        if address in practices and sep and domain_sep and password:
            if address in passwords:
                raise ValueError(f"Doppelter GreenMail-Login für {address}.")
            passwords[address] = password
    if passwords.keys() != practices.keys():
        raise ValueError("Die GreenMail-Benutzerliste enthält nicht alle Praxispostfächer.")
    target.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    fd, temp = tempfile.mkstemp(dir=target.parent)
    try:
        with os.fdopen(fd, "w", encoding="utf-8") as stream:
            json.dump(passwords, stream)
            stream.write("\n")
        os.replace(temp, target)
    finally:
        Path(temp).unlink(missing_ok=True)
    print(f"{len(passwords)} Praxiszugänge in {target} gespeichert.")


def load_credentials(path, practices):
    if not path.is_file():
        raise ValueError("Praxiszugänge fehlen. Führe zuerst den Befehl «zugangsdaten» aus.")
    if path.stat().st_mode & 0o077:
        raise ValueError(f"Die Passwortdatei muss allein dem Pi-Benutzer zugänglich sein: {path}")
    passwords = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(passwords, dict) or passwords.keys() != practices.keys():
        raise ValueError("Die gespeicherten Praxiszugänge stimmen nicht mit der CSV überein.")
    return passwords


def open_state(path):
    path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
    connection = sqlite3.connect(path, timeout=10, autocommit=False)
    connection.row_factory = sqlite3.Row
    connection.executescript("""
        CREATE TABLE IF NOT EXISTS rounds (
            id INTEGER PRIMARY KEY, seed TEXT NOT NULL, started INTEGER NOT NULL
        );
        CREATE TABLE IF NOT EXISTS profiles (
            round_id INTEGER NOT NULL, address TEXT NOT NULL, roles TEXT NOT NULL,
            tone TEXT NOT NULL, length TEXT NOT NULL, attachments TEXT NOT NULL DEFAULT 'keine',
            pdf_count INTEGER NOT NULL DEFAULT 0, jpg_count INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY (round_id, address)
        );
        CREATE TABLE IF NOT EXISTS incoming (
            address TEXT NOT NULL, fingerprint TEXT NOT NULL, round_id INTEGER NOT NULL,
            subject TEXT NOT NULL, received INTEGER NOT NULL,
            PRIMARY KEY (address, fingerprint)
        );
        CREATE TABLE IF NOT EXISTS outbox (
            id INTEGER PRIMARY KEY, round_id INTEGER NOT NULL, address TEXT NOT NULL,
            fingerprint TEXT NOT NULL, message_id TEXT NOT NULL UNIQUE, scenario TEXT NOT NULL,
            expected TEXT NOT NULL, message BLOB NOT NULL, due INTEGER NOT NULL,
            status TEXT NOT NULL DEFAULT 'geplant', sent INTEGER, attempts INTEGER NOT NULL DEFAULT 0,
            reply_to_offer TEXT
        );
        CREATE TABLE IF NOT EXISTS poll_status (
            id INTEGER PRIMARY KEY CHECK (id = 1), checked INTEGER NOT NULL,
            reached INTEGER NOT NULL, total INTEGER NOT NULL
        );
    """)
    if "reply_to_offer" not in {column["name"] for column in connection.execute("PRAGMA table_info(outbox)")}:
        connection.execute("ALTER TABLE outbox ADD COLUMN reply_to_offer TEXT")
    profile_columns = {column["name"] for column in connection.execute("PRAGMA table_info(profiles)")}
    if "attachments" not in profile_columns:
        connection.execute("ALTER TABLE profiles ADD COLUMN attachments TEXT NOT NULL DEFAULT 'keine'")
    if "pdf_count" not in profile_columns or "jpg_count" not in profile_columns:
        if "pdf_count" not in profile_columns:
            connection.execute("ALTER TABLE profiles ADD COLUMN pdf_count INTEGER NOT NULL DEFAULT 0")
        if "jpg_count" not in profile_columns:
            connection.execute("ALTER TABLE profiles ADD COLUMN jpg_count INTEGER NOT NULL DEFAULT 0")
        profiles = connection.execute("""
            SELECT profiles.round_id, profiles.address, profiles.attachments, rounds.seed
            FROM profiles JOIN rounds ON rounds.id=profiles.round_id
            WHERE profiles.attachments <> 'keine'
        """).fetchall()
        connection.executemany(
            "UPDATE profiles SET pdf_count=?, jpg_count=? WHERE round_id=? AND address=?",
            [(*attachment_counts(row["seed"], row["address"], row["attachments"]), row["round_id"], row["address"])
             for row in profiles],
        )
    connection.execute("CREATE INDEX IF NOT EXISTS outbox_offer_replies ON outbox(reply_to_offer)")
    connection.commit()
    return connection


def new_round(db, practices, seed):
    seed = str(seed if seed is not None else secrets.randbits(63))
    rng = random.Random(seed)
    roles = list(ROUND_ROLES)
    rng.shuffle(roles)
    lengths = ["kurz"] * 6 + ["mittel"] * 8 + ["lang"] * 6
    rng.shuffle(lengths)
    modes = ["keine"] * 8 + ["pdf"] * 5 + ["signatur"] * 4 + ["beides"] * 3
    random.Random(f"{seed}:anhänge").shuffle(modes)
    with db:
        row = db.execute("INSERT INTO rounds (seed, started) VALUES (?, ?)", (seed, int(time.time())))
        round_id = row.lastrowid
        db.executemany(
            "INSERT INTO profiles (round_id, address, roles, tone, length, attachments, pdf_count, jpg_count)"
            " VALUES (?, ?, ?, ?, ?, ?, ?, ?)",
            [(round_id, address, json.dumps(role, ensure_ascii=False), rng.choice(TONES), length, mode,
              *attachment_counts(seed, address, mode))
             for address, role, length, mode in zip(sorted(practices), roles, lengths, modes, strict=True)],
        )
    return round_id, seed


def active_round(db):
    row = db.execute("SELECT * FROM rounds ORDER BY id DESC LIMIT 1").fetchone()
    db.commit()
    return row


def expected_result(scenario, local_day, appointment, deadline, revisit, practice):
    tasks = []
    for task in scenario.tasks:
        details = {"typ": task, "pflicht": True}
        if task == "Wiedervorlage_pruefen":
            details.update(faellig_am=revisit.isoformat(), bedingung="weiterer Bedarf")
        elif task == "Warteliste_nachfragen":
            details.update(orientierung_ab=revisit.isoformat(), bedingung="bis dahin keine Nachricht")
        elif task == "Termin_bestaetigen":
            details.update(faellig_am=deadline.isoformat(), termin=appointment.isoformat(),
                           kanal=scenario.confirmation_channel)
            if scenario.confirmation_channel == "Telefon":
                details.update(telefon=practice["Telefon"], zeitfenster=practice["OpeningHours"])
        elif task in {"Telefonischer_Rueckruf", "Anruf_nach_Bestaetigung"}:
            details.update(typ="Telefonischer_Rueckruf", zeitfenster=practice["OpeningHours"])
            if task == "Anruf_nach_Bestaetigung":
                details["nach"] = "Eingangsbestätigung der Praxis für die Unterlagen"
        elif task == "Unterlagen_optional":
            details.update(typ="Unterlagen_senden", pflicht=False, bedingung="Befund liegt vor")
        tasks.append(details)
    return {"aussagen": scenario.statements, "aufgaben": tasks, "bezugsdatum": local_day.isoformat()}


class ReplyHtmlParser(HTMLParser):
    def __init__(self):
        super().__init__()
        self.parts = []
        self.quoted = 0

    def handle_starttag(self, tag, attrs):
        if tag == "blockquote":
            self.quoted += 1
        elif not self.quoted and tag in {"br", "p", "div", "li"}:
            self.parts.append("\n")

    def handle_endtag(self, tag):
        if tag == "blockquote" and self.quoted:
            self.quoted -= 1
        elif not self.quoted and tag in {"p", "div", "li"}:
            self.parts.append("\n")

    def handle_data(self, data):
        if not self.quoted:
            self.parts.append(data)


def reply_text(message):
    body = message.get_body(preferencelist=("plain", "html"))
    if body is None:
        return ""
    content = body.get_content(errors="replace")
    if body.get_content_subtype() == "html":
        parser = ReplyHtmlParser()
        parser.feed(content)
        content = "".join(parser.parts)
    lines = []
    for line in content.splitlines():
        line = line.strip()
        if re.match(
            r"^(?:[-_]{2,}|(?:am |on ).{0,300}(?:schrieb|wrote).{0,200}:|"
            r"(?:von|from|gesendet|sent):|mit freundlichen grüßen|freundliche grüße|viele grüße)",
            line, re.IGNORECASE,
        ):
            break
        if not line.startswith(">"):
            lines.append(line)
    return " ".join(" ".join(lines).casefold().split())


def appointment_intent(body, subject):
    if re.search(
        r"\b(?:ersatztermin|(?:ein\w* )?(?:andere\w*|alternative\w*|neu\w*) termin|"
        r"termin\w*.{0,65}(?:verschieben|verlegen)|(?:verschieb|verleg)\w*.{0,65}termin|"
        r"(?:ginge|wäre).{0,45}stattdessen)\b", body,
    ):
        return "Ersatztermin angeboten"
    if re.search(r"\b(?:nicht|keinesfalls).{0,15}(?:absagen|stornieren)\b", body):
        return None
    if re.search(
        r"\b(?:sag\w*.{0,65}\bab\b|absag\w*|stornier\w*|lehn\w*.{0,65}\bab\b|ablehnen|"
        r"(?:kann|werde|muss).{0,85}(?:nicht|leider nicht).{0,45}(?:wahrnehmen|annehmen|kommen|bestätigen)|"
        r"(?:passt|geht|klappt).{0,25}\bnicht|bin.{0,25}verhindert|habe.{0,25}keinen bedarf)\b", body,
    ):
        return "Termin abgesagt"
    if re.search(r"\b(?:vorbehaltlich|unter vorbehalt|vielleicht|falls|eventuell)\b", body):
        return None
    if re.search(
        r"\b(?:bestätige(?:n)? (?:ich |wir )?(?:den|ihren|hiermit)|(?:nehme|nehmen).{0,65}\ban\b|"
        r"(?:termin|uhr).{0,55}\bpasst\b|passt (?:mir|uns)|"
        r"(?:komme|kommen|bin) (?:ich |wir )?(?:gerne?|dabei)|(?:kann|werde).{0,65}wahrnehmen|"
        r"(?:ich|wir) sag\w*.{0,65}\bzu\b|(?:sagen|sage) gerne? zu)\b", body,
    ) or re.fullmatch(r"(?:ja|(?:ja[, ]+)?(?:gerne?|passt|einverstanden))[.! ]*", body):
        return "Termin angenommen"
    if not body or re.fullmatch(r"(?:danke|vielen dank)[.! ]*", body):
        title = re.sub(r"^(?:re|aw):\s*", "", subject, flags=re.I)
        if re.fullmatch(r"bestätigung des termins|terminbestätigung", title, flags=re.I):
            return "Termin angenommen"
        if re.fullmatch(r"terminabsage|absage des termins", title, flags=re.I):
            return "Termin abgesagt"
    return None


def appointment_details(offer):
    expected = json.loads(offer["expected"])
    task = next(task for task in expected["aufgaben"] if task["typ"] == "Termin_bestaetigen")
    return (
        datetime.fromisoformat(task["termin"]).date(), expected["terminzeit"],
        datetime.fromisoformat(task["faellig_am"]).date(),
    )


def offer_variant(offer):
    stored = json.loads(offer["expected"]).get("terminvariante", offer["scenario"])
    return stored if stored in SCENARIOS else "Terminangebot"


def matches_appointment_date(offer, dates):
    day, _, _ = appointment_details(offer)
    return any(
        (int(d), int(m)) == (day.day, day.month) and (not y or int(y) == day.year % (10 ** len(y)))
        for d, m, y in dates
    )


def find_offer(db, address, header, dates, intent):
    subject = str(header.get("Subject", "")).strip()
    base_subject = re.sub(r"^(?:(?:re|aw):\s*)+", "", subject, flags=re.I).casefold()
    reply_subject = base_subject != subject.casefold()
    decision_subject = re.fullmatch(r"bestätigung des termins|terminbestätigung|terminabsage|absage des termins", base_subject)
    references = MESSAGE_ID.findall(str(header.get("In-Reply-To", "")))
    references.extend(reversed(MESSAGE_ID.findall(str(header.get("References", "")))))
    if not (references or intent or reply_subject or decision_subject):
        return None
    placeholders = ",".join("?" for _ in APPOINTMENT_OFFERS)
    offers = db.execute(f"""
        SELECT o.*, incoming.subject,
            (SELECT scenario FROM outbox f WHERE f.reply_to_offer=o.message_id
             AND f.scenario NOT IN ('Terminzusage klären', 'Telefonische Bestätigung nötig')
             AND f.status IN ('geplant', 'sendet', 'gesendet', 'unsicher') ORDER BY f.id DESC LIMIT 1) AS resolution
        FROM outbox o JOIN incoming USING (address, fingerprint)
        WHERE o.address=? AND o.scenario IN ({placeholders})
          AND o.status IN ('gesendet', 'unsicher')
        ORDER BY o.id DESC
    """, (address, *APPOINTMENT_OFFERS)).fetchall()
    by_id = {offer["message_id"]: offer for offer in offers}
    for reference in dict.fromkeys(references):
        if reference in by_id:
            return by_id[reference]
        linked = db.execute(
            "SELECT reply_to_offer FROM outbox WHERE address=? AND message_id=?", (address, reference),
        ).fetchone()
        if linked and linked["reply_to_offer"] in by_id:
            return by_id[linked["reply_to_offer"]]
    if any(reference.endswith("@ttp-simulator.test>") for reference in references):
        return None
    sent = [offer for offer in offers if offer["status"] == "gesendet"]
    actionable = [offer for offer in sent if offer["resolution"] in {None, "Termin angenommen"}]
    exact_dates = [offer for offer in sent if dates and matches_appointment_date(offer, dates)]
    if len(exact_dates) == 1 and (intent or reply_subject or decision_subject):
        return exact_dates[0]
    if reply_subject:
        matching_subject = [offer for offer in actionable if re.sub(
            r"^(?:(?:re|aw):\s*)+", "", offer["subject"].strip(), flags=re.I,
        ).casefold() == base_subject]
        if len(matching_subject) == 1:
            return matching_subject[0]
    if (intent or decision_subject) and len(actionable) == 1:
        return actionable[0]
    return None


def appointment_followup(offer, intent, body, dates, today):
    resolution = offer["resolution"]
    if resolution in {"Terminangebot abgelaufen", "Termin abgesagt"} and intent == "Ersatztermin angeboten":
        return intent
    if resolution not in {None, "Termin angenommen"} or (resolution and resolution == intent):
        return None
    if resolution and not intent:
        return None
    day, time, deadline = appointment_details(offer)
    if intent == "Termin angenommen":
        times = re.findall(r"\b(\d{1,2})(?::(\d{2})|\.(\d{2})\s*uhr|\s*uhr\b)", body)
        if (dates and not matches_appointment_date(offer, dates)) or (
            times and tuple(map(int, time.split(":"))) not in {(int(h), int(m or alt or 0)) for h, m, alt in times}
        ):
            return "Terminzusage klären"
        if today > deadline:
            return "Terminangebot abgelaufen"
        if SCENARIOS[offer_variant(offer)].confirmation_channel == "Telefon":
            return "Telefonische Bestätigung nötig"
    if intent == "Termin abgesagt" and dates and not matches_appointment_date(offer, dates):
        return "Terminzusage klären"
    if today > day and intent == "Termin abgesagt":
        return "Terminangebot abgelaufen"
    return intent or "Terminzusage klären"


def add_test_attachments(message, paragraphs, pdf_count, jpg_count, reference):
    rng = random.Random(f"{reference}:testanhaenge")
    pdfs = rng.sample(PDF_FILES, pdf_count)
    images = rng.sample(SIGNATURE_FILES, jpg_count)
    paragraphs = list(paragraphs)
    if pdfs:
        paragraphs.insert(-1, "Im Anhang finden Sie Informationsmaterial unserer Praxis.")

    message.set_content("\n\n".join(paragraphs), cte="quoted-printable")
    if images:
        prefix = hashlib.sha256(reference.encode()).hexdigest()[:24]
        content_ids = [f"{prefix}.{index}@ttp-simulator.test" for index in range(1, len(images) + 1)]
        body = "".join(f"<p>{'<br>'.join(escape(paragraph).splitlines())}</p>" for paragraph in paragraphs)
        signature = "".join(f'<p><img src="cid:{cid}" width="520" height="128" alt="Fiktive Praxissignatur"></p>'
                            for cid in content_ids)
        message.add_alternative(
            '<!doctype html><html lang="de"><body>' + body + signature + "</body></html>",
            subtype="html", cte="quoted-printable",
        )
        html_part = message.get_payload()[-1]
        for image, cid in zip(images, content_ids, strict=True):
            html_part.add_related((ATTACHMENT_FOLDER / image).read_bytes(), maintype="image", subtype="jpeg",
                                  cid=f"<{cid}>", filename=image, disposition="inline")
    for name in pdfs:
        message.add_attachment((ATTACHMENT_FOLDER / name).read_bytes(), maintype="application", subtype="pdf", filename=name)
    return pdfs, images


def compose_reply(catalog, practice, profile, header, scenario_name, scheduled, reference, rng, offer=None):
    if scenario_name == "Ersatztermin angeboten":
        variant = offer_variant(offer)
        scenario = SCENARIOS[variant]
    else:
        variant = scenario_name
        scenario = (APPOINTMENT_REPLIES if offer else SCENARIOS)[scenario_name]
    tone, length = profile["tone"], profile["length"]
    local_day = datetime.fromtimestamp(scheduled, TIME_ZONE).date()
    weeks = rng.choice((4, 6, 8, 10, 12))
    revisit = local_day + timedelta(weeks=weeks)
    deadline = local_day + timedelta(days=rng.choice((2, 3, 4)))
    appointment = deadline + timedelta(days=rng.choice((3, 5, 8)))
    while appointment.weekday() >= 5:
        appointment += timedelta(days=1)
    appointment_time = rng.choice(("09:00", "10:30", "11:00"))
    if offer:
        offered_day, offered_time, offered_deadline = appointment_details(offer)
        if scenario_name == "Ersatztermin angeboten":
            appointment = max(appointment, offered_day + timedelta(days=3))
            while appointment.weekday() >= 5:
                appointment += timedelta(days=1)
        else:
            appointment, appointment_time, deadline = offered_day, offered_time, offered_deadline
    values = {
        "wochen": weeks, "wiedervorlage": revisit.strftime("%d.%m.%Y"),
        "termin": appointment.strftime("%d.%m.%Y"), "terminzeit": appointment_time,
        "frist": deadline.strftime("%d.%m.%Y"), "telefon": practice["Telefon"],
    }
    paragraphs = [rng.choice(catalog["ansprache"][tone])]
    if offer:
        paragraphs.append(rng.choice(catalog["hinleitung_folge"][tone]))
    elif length != "kurz":
        paragraphs.append(rng.choice(catalog["hinleitung"][tone]))
    else:
        paragraphs.append("vielen Dank für Ihre Nachricht.")
    paragraphs.extend(rng.choice(catalog["kernaussagen"][block]).format(**values) for block in scenario.blocks)
    if length == "lang":
        paragraphs.extend(rng.choice(catalog["zusaetze"][block]).format(**values)
                          for block in scenario.additions)
    signature = [rng.choice(catalog["abschluss"][tone]), "Das Praxisteam", practice["Name"]]
    if length != "kurz":
        signature.extend(line for line in (practice["Strasse"], f'{practice["PLZ"]} {practice["Ort"]}'.strip()) if line)
    if practice["Telefon"]:
        signature.append(f'Telefon {practice["Telefon"]}')
    if practice["OpeningHours"]:
        signature.append(f'Sprechzeiten {practice["OpeningHours"]}')
    if length == "lang" and practice["Website"]:
        signature.append(practice["Website"])
    paragraphs.append("\n".join(signature))

    message = EmailMessage(policy=policy.SMTP)
    message["From"] = Address(display_name=practice["Name"], addr_spec=practice["Email"])
    message["To"] = SEEKER
    message["Date"] = format_datetime(datetime.fromtimestamp(scheduled, TIME_ZONE))
    message["Message-ID"] = reference
    subject = " ".join(str(header.get("Subject", "Ihre Anfrage")).split())
    message["Subject"] = "Re: " + re.sub(r"^(?:Re:\s*)+", "", subject, flags=re.IGNORECASE)[:200]
    originals = MESSAGE_ID.findall(str(header.get("Message-ID", "")))
    parents = MESSAGE_ID.findall(str(header.get("References", "")) + " " + str(header.get("In-Reply-To", "")))
    if offer:
        parents.append(offer["message_id"])
    if originals:
        message["In-Reply-To"] = originals[0]
        parents.append(originals[0])
    elif offer:
        message["In-Reply-To"] = offer["message_id"]
    if parents:
        message["References"] = " ".join(list(dict.fromkeys(parents))[-12:])
    message["X-TTP-Simulator"] = "Praxis-Antwort"
    if scenario_name == "Eingangsbestätigung":
        message["Auto-Submitted"] = "auto-replied"
    pdfs, images = add_test_attachments(message, paragraphs, profile["pdf_count"], profile["jpg_count"], reference)
    expected = expected_result(scenario, local_day, appointment, deadline, revisit, practice)
    expected.update(anhaenge=pdfs, inline_bilder=images)
    if "Terminangebot" in expected["aussagen"]:
        expected.update(terminzeit=appointment_time, terminvariante=variant)
    elif offer:
        expected.update(termin=appointment.isoformat(), terminzeit=appointment_time)
    return message.as_bytes(), json.dumps(expected, ensure_ascii=False)


def stage_message(db, round_id, address, practice, profile, catalog, raw, immediate):
    header = BytesParser(policy=policy.default).parsebytes(raw)
    sender = getattr(header.get("From"), "addresses", ())
    auto_submitted = str(header.get("Auto-Submitted", "no")).split(";")[0].strip().lower()
    if (len(sender) != 1 or sender[0].addr_spec.lower() != SEEKER
            or auto_submitted != "no" or header.get("X-TTP-Simulator") is not None):
        return
    source_ids = MESSAGE_ID.findall(str(header.get("Message-ID", "")))
    fingerprint = hashlib.sha256(source_ids[0].encode() if source_ids else raw).hexdigest()
    received = int(time.time())
    with db:
        claim = db.execute(
            "INSERT OR IGNORE INTO incoming VALUES (?, ?, ?, ?, ?)",
            (address, fingerprint, round_id, str(header.get("Subject", ""))[:200], received),
        )
        if not claim.rowcount:
            return
        rng = random.Random(f'{profile["seed"]}:{address}:{fingerprint}')
        body = reply_text(header)
        subject = str(header.get("Subject", ""))
        intent = appointment_intent(body, subject)
        dates = re.findall(r"\b(\d{1,2})\.(0?[1-9]|1[0-2])\.(?:(\d{4}|\d{2})\b)?", body)
        offer = find_offer(db, address, header, dates, intent)
        if offer:
            today = datetime.fromtimestamp(received, TIME_ZONE).date()
            reply = appointment_followup(offer, intent, body, dates, today)
            if not reply:
                print(f"{address}: Terminantwort bereits verarbeitet.", flush=True)
                return
            roles = [reply]
        elif intent == "Termin angenommen" or re.search(
            r"\b(?:bestätigung des termins|terminbestätigung|terminabsage)\b", subject, re.I,
        ) or (intent and "@ttp-simulator.test>" in str(header.get("In-Reply-To", ""))):
            print(f"{address}: Terminantwort konnte keinem Angebot eindeutig zugeordnet werden.", flush=True)
            return
        else:
            roles = json.loads(profile["roles"])

        for index, role in enumerate(roles):
            if not offer and not SCENARIOS[role].blocks:
                print(f"{address}: keine Antwort vorgesehen.", flush=True)
                continue
            delay = 0 if immediate else rng.randint(6, 24) + index * rng.randint(50, 90)
            scheduled = received + delay
            digest = hashlib.sha256(f"{address}:{fingerprint}:{index}".encode()).hexdigest()
            message_id = f"<{digest}@ttp-simulator.test>"
            mail, expected = compose_reply(
                catalog, practice, profile, header, role, scheduled, message_id, rng, offer,
            )
            db.execute(
                "INSERT INTO outbox (round_id, address, fingerprint, message_id, scenario, expected, message, due, reply_to_offer)"
                " VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)",
                (round_id, address, fingerprint, message_id, role, expected, mail, scheduled,
                 offer["message_id"] if offer else None),
            )
            print(f"{address}: {role} geplant ({delay} s).", flush=True)


def poll_inbox(db, address, practice, password, profile, catalog, immediate):
    with imaplib.IMAP4(MAIL_HOST, 3143, timeout=6) as client:
        client.login(address, password)
        status, _ = client.select("INBOX", readonly=True)
        if status != "OK":
            raise RuntimeError("Posteingang konnte nicht geöffnet werden.")
        status, data = client.uid("search", None, "FROM", SEEKER)
        if status != "OK":
            raise RuntimeError("Posteingang konnte nicht durchsucht werden.")
        for uid in data[0].split():
            status, parts = client.uid("fetch", uid, "(BODY.PEEK[HEADER])")
            if status != "OK":
                raise RuntimeError("Mailkopf konnte nicht gelesen werden.")
            raw_header = next((part[1] for part in parts if isinstance(part, tuple)), None)
            if raw_header is None:
                continue
            header = BytesHeaderParser(policy=policy.default).parsebytes(raw_header)
            source_ids = MESSAGE_ID.findall(str(header.get("Message-ID", "")))
            if source_ids:
                fingerprint = hashlib.sha256(source_ids[0].encode()).hexdigest()
                known = db.execute(
                    "SELECT 1 FROM incoming WHERE address=? AND fingerprint=?", (address, fingerprint),
                ).fetchone()
                db.commit()
                if known:
                    continue
            status, parts = client.uid("fetch", uid, "(BODY.PEEK[])")
            if status != "OK":
                raise RuntimeError("Mail konnte nicht gelesen werden.")
            raw = next((part[1] for part in parts if isinstance(part, tuple)), None)
            if raw is not None:
                stage_message(db, profile["round_id"], address, practice, profile, catalog, raw, immediate)


def record_smtp_failure(db, row, error, phase):
    explicit = isinstance(error, (smtplib.SMTPResponseException, smtplib.SMTPRecipientsRefused))
    if phase != "send" or explicit:
        code = error.smtp_code if isinstance(error, smtplib.SMTPResponseException) else 0
        retry = row["attempts"] < 2 and (code == 0 or 400 <= code < 500)
        status = "geplant" if retry else "fehlgeschlagen"
    else:
        status = "unsicher"
    with db:
        db.execute("UPDATE outbox SET status=?, due=? WHERE id=?", (status, int(time.time()) + 45, row["id"]))
    print(f'{row["address"]}: SMTP {status} ({type(error).__name__}).', file=sys.stderr, flush=True)


def send_due(db, passwords, stop_requested=None):
    rows = db.execute(
        "SELECT * FROM outbox WHERE status='geplant' AND due<=? ORDER BY due, id", (int(time.time()),),
    ).fetchall()
    db.commit()
    for row in rows:
        if stop_requested is not None and stop_requested():
            return
        with db:
            db.execute("UPDATE outbox SET status='sendet', attempts=attempts+1 WHERE id=?", (row["id"],))
        smtp = None
        phase = "connect"
        try:
            smtp = smtplib.SMTP(MAIL_HOST, 3025, timeout=8)
            smtp.login(row["address"], passwords[row["address"]])
            phase = "send"
            smtp.sendmail(row["address"], [SEEKER], row["message"])
        except (smtplib.SMTPException, OSError) as error:
            record_smtp_failure(db, row, error, phase)
        else:
            with db:
                db.execute("UPDATE outbox SET status='gesendet', sent=? WHERE id=?", (int(time.time()), row["id"]))
            print(f'{row["address"]}: {row["scenario"]} gesendet.', flush=True)
        finally:
            if smtp is not None:
                smtp.close()


def run(db, args, practices):
    passwords = load_credentials(args.credentials, practices)
    catalog = json.loads(args.bausteine.read_text(encoding="utf-8"))
    missing = [name for name in (*PDF_FILES, *SIGNATURE_FILES) if not (ATTACHMENT_FOLDER / name).is_file()]
    if missing:
        raise ValueError(f"Testanhänge fehlen in {ATTACHMENT_FOLDER}: {', '.join(missing)}")
    with args.state.with_suffix(".lock").open("a+") as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            raise ValueError("Der Simulator läuft bereits.") from None
        token = secrets.token_hex(16)
        lock.truncate(0)
        lock.write(token)
        lock.flush()

        def stop_requested():
            try:
                return args.state.with_suffix(".stop").read_text(encoding="ascii").strip() == token
            except FileNotFoundError:
                return False

        with db:
            db.execute("UPDATE outbox SET status='unsicher' WHERE status='sendet'")
        if active_round(db) is None:
            number, seed = new_round(db, practices, None)
            print(f"Runde {number}, Seed {seed}.", flush=True)
        print(f"{len(practices)} Praxispostfächer werden überwacht. Strg+C beendet den Lauf.", flush=True)
        failures = {}
        while not stop_requested():
            round_id = active_round(db)["id"]
            profiles = db.execute(
                "SELECT profiles.*, rounds.seed FROM profiles JOIN rounds ON rounds.id=round_id WHERE round_id=?",
                (round_id,),
            ).fetchall()
            db.commit()
            if {row["address"] for row in profiles} != practices.keys():
                raise ValueError("Die Praxen wurden geändert. Erstelle zuerst eine neue Runde.")
            for profile in profiles:
                if stop_requested():
                    break
                address = profile["address"]
                try:
                    poll_inbox(db, address, practices[address], passwords[address], profile, catalog, args.sofort)
                except (OSError, imaplib.IMAP4.error, RuntimeError) as error:
                    failures[address] = failures.get(address, 0) + 1
                    if failures[address] == 1 or failures[address] % 10 == 0:
                        print(f"{address}: IMAP-Fehler ({type(error).__name__}).", file=sys.stderr, flush=True)
                else:
                    failures.pop(address, None)
            else:
                with db:
                    db.execute(
                        "INSERT OR REPLACE INTO poll_status VALUES (1, ?, ?, ?)",
                        (int(time.time()), len(profiles) - len(failures), len(profiles)),
                    )
            send_due(db, passwords, stop_requested)
            if args.einmal:
                return 1 if failures else 0
            for _ in range(5):
                if stop_requested():
                    break
                time.sleep(1)
        print("Simulator gestoppt. Geplante Antworten bleiben gespeichert.", flush=True)
    return 0


def worker_token(state):
    with state.with_suffix(".lock").open("a+") as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            lock.seek(0)
            return lock.read().strip()
    return None


def start_worker(args):
    token = worker_token(args.state)
    if token == MAINTENANCE:
        print("Die Posteingänge werden gerade geleert.")
        return
    if token is not None:
        print("Der Simulator läuft bereits.")
        return
    command = [
        sys.executable, str(Path(__file__).resolve()),
        "--csv", str(args.csv.resolve()), "--bausteine", str(args.bausteine.resolve()),
        "--state", str(args.state.resolve()), "--credentials", str(args.credentials.resolve()), "start",
    ]
    log_path = args.state.with_suffix(".log")
    with log_path.open("a", encoding="utf-8") as log:
        process = subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=log, stderr=log, start_new_session=True)
    for _ in range(30):
        if worker_token(args.state):
            print("Simulator gestartet.")
            return
        if process.poll() is not None:
            print(f"Start fehlgeschlagen. Meldungen stehen in {log_path}.")
            return
        time.sleep(0.1)
    print(f"Start läuft. Meldungen stehen in {log_path}.")


def stop_worker(state):
    token = worker_token(state)
    if token is None:
        print("Der Simulator ist ausgeschaltet.")
        return
    if token == MAINTENANCE:
        print("Die Posteingänge werden gerade geleert.")
        return
    if not token:
        print("Der Simulator startet gerade. Versuche es gleich erneut.")
        return
    state.with_suffix(".stop").write_text(token, encoding="ascii")
    for _ in range(24):
        if worker_token(state) is None:
            print("Simulator gestoppt.")
            return
        time.sleep(0.5)
    print("Stopp angefordert. Der laufende Mailvorgang wird noch abgeschlossen.")


def round_counts(db, round_id):
    return db.execute("""
        SELECT
            (SELECT COUNT(*) FROM incoming WHERE round_id=:round) AS received,
            (SELECT COUNT(*) FROM incoming
             WHERE round_id=:round AND NOT EXISTS (
               SELECT 1 FROM outbox WHERE outbox.address=incoming.address
                   AND outbox.fingerprint=incoming.fingerprint
             )) AS unanswered,
            COUNT(*) FILTER (WHERE status='gesendet') AS sent,
            COUNT(*) FILTER (WHERE status IN ('geplant', 'sendet')) AS queued,
            COUNT(*) FILTER (WHERE status IN ('fehlgeschlagen', 'unsicher')) AS errors,
            COUNT(*) FILTER (WHERE status='abgebrochen') AS cancelled
        FROM outbox WHERE round_id=:round
    """, {"round": round_id}).fetchone()


def format_timestamp(value):
    return datetime.fromtimestamp(value, TIME_ZONE).strftime("%d.%m. %H:%M:%S")


def print_overview(db, state):
    token = worker_token(state)
    if token == MAINTENANCE:
        print("Simulator pausiert für die Postfachverwaltung")
    else:
        print("Simulator läuft" if token is not None else "Simulator ausgeschaltet")
    active = active_round(db)
    if active is None:
        print("Noch keine Testrunde.")
    else:
        counts = round_counts(db, active["id"])
        summary = (
            f'Runde {active["id"]} | Eingang {counts["received"]} | Gesendet {counts["sent"]} | '
            f'Geplant {counts["queued"]} | Ohne Antwort {counts["unanswered"]} | Fehler {counts["errors"]}'
        )
        if counts["cancelled"]:
            summary += f' | Abgebrochen {counts["cancelled"]}'
        print(summary)
    checked = db.execute("SELECT * FROM poll_status WHERE id=1").fetchone()
    db.commit()
    if checked:
        print(f'Letzte IMAP-Prüfung {format_timestamp(checked["checked"])}: '
              f'{checked["reached"]}/{checked["total"]} Praxispostfächer erreichbar.')


def print_activity(db):
    events = db.execute("""
        SELECT received AS at, address, 'Anfrage eingegangen' AS event FROM incoming
        UNION ALL
        SELECT sent AS at, address, 'Gesendet: ' || scenario FROM outbox WHERE sent IS NOT NULL
        ORDER BY at DESC LIMIT 8
    """).fetchall()
    db.commit()
    if events:
        print("\nLetzte Aktivitäten")
        for row in events:
            print(f'{format_timestamp(row["at"])}  {row["event"]}  {row["address"]}')


def print_status(db, practices):
    active = active_round(db)
    if active is None:
        print("Noch keine Testrunde. «start» erstellt die erste Runde.")
        return
    print(f'Runde {active["id"]}, Seed {active["seed"]}')
    for row in db.execute("SELECT * FROM profiles WHERE round_id=? ORDER BY address", (active["id"],)):
        roles = " → ".join(json.loads(row["roles"]))
        address = row["address"]
        name = practices.get(address, {}).get("Name", address)
        attachments = describe_attachments(row["pdf_count"], row["jpg_count"])
        print(f'{name} <{address}>: {roles} ({row["tone"]}, {row["length"]}) | {attachments}')
    totals = db.execute("SELECT status, COUNT(*) AS total FROM outbox GROUP BY status ORDER BY status").fetchall()
    db.commit()
    if totals:
        print("Versandstatus aller Runden")
        for row in totals:
            print(f'{row["status"]}: {row["total"]}')


def print_protocol(db):
    for row in db.execute(
        "SELECT round_id, address, subject, received FROM incoming WHERE NOT EXISTS "
        "(SELECT 1 FROM outbox WHERE outbox.address=incoming.address AND outbox.fingerprint=incoming.fingerprint)"
    ):
        print(json.dumps(dict(row) | {"status": "keine Antwort erwartet", "aussagen": [], "aufgaben": []}, ensure_ascii=False))
    for row in db.execute("""
        SELECT outbox.id, outbox.round_id, outbox.address, outbox.message_id, outbox.scenario,
               incoming.subject, outbox.expected, outbox.status, outbox.sent
        FROM outbox JOIN incoming USING (address, fingerprint)
        ORDER BY outbox.id
    """):
        details = dict(row)
        details.update(json.loads(details.pop("expected")))
        print(json.dumps(details, ensure_ascii=False))
    db.commit()


def choose_account(practices, include_seeker=False):
    accounts = sorted(practices) + ([SEEKER] if include_seeker else [])
    for index, address in enumerate(accounts, 1):
        name = "Suchenden-Postfach" if address == SEEKER else practices[address]["Name"]
        print(f" {index:2}  {address}  ({name})")
    choice = input("Nummer oder Mailadresse (leer = zurück): ").strip().lower()
    if not choice:
        return None
    if choice.isdecimal() and 1 <= int(choice) <= len(accounts):
        return accounts[int(choice) - 1]
    if choice in accounts:
        return choice
    raise ValueError("Diese Mailadresse gehört zu keinem ausgewählten Testpostfach.")


def set_attachment_mode(db, practices, address, mode):
    if address not in practices or mode not in ATTACHMENT_MODES:
        raise ValueError("Bitte eine gültige Praxisadresse und einen Anhangmodus angeben.")
    active = active_round(db)
    if active is None:
        round_id, seed = new_round(db, practices, None)
        print(f"Runde {round_id} erstellt (Seed {seed}).")
    else:
        round_id, seed = active["id"], active["seed"]
    pdf_count, jpg_count = attachment_counts(seed, address, mode)
    with db:
        row = db.execute(
            "UPDATE profiles SET attachments=?, pdf_count=?, jpg_count=? WHERE address=? AND round_id=?",
            (mode, pdf_count, jpg_count, address, round_id),
        )
        if not row.rowcount:
            raise ValueError("Die Praxis fehlt in der laufenden Runde. Erstelle zuerst eine neue Runde.")
    print(f"{address}: {describe_attachments(pdf_count, jpg_count)} (Runde {round_id}, für neu vorbereitete Antworten).")


def choose_attachment_mode(db, practices):
    address = choose_account(practices)
    if address is None:
        return
    modes = list(ATTACHMENT_MODES)
    print(f"Anhänge für {address}")
    for index, mode in enumerate(modes, 1):
        print(f" {index}  {ATTACHMENT_MODES[mode]}")
    choice = input("Anhangmodus (leer = zurück): ").strip()
    if not choice:
        return
    if not choice.isdecimal() or not 1 <= int(choice) <= len(modes):
        raise ValueError("Bitte die Nummer eines Anhangmodus eingeben.")
    set_attachment_mode(db, practices, address, modes[int(choice) - 1])


def terminal_field(value, fallback="", limit=120):
    cleaned = " ".join("".join(character if character.isprintable() else " " for character in str(value or "")).split())
    return (cleaned[:limit - 1] + "…" if len(cleaned) > limit else cleaned) or fallback


def read_mailbox_summary(address, password, limit):
    messages = []
    with imaplib.IMAP4(MAIL_HOST, 3143, timeout=6) as client:
        client.login(address, password)
        if client.select("INBOX", readonly=True)[0] != "OK":
            raise RuntimeError("Posteingang konnte nicht geöffnet werden.")
        status, data = client.uid("search", None, "ALL")
        if status != "OK":
            raise RuntimeError("Posteingang konnte nicht durchsucht werden.")
        uids = (data[0] or b"").split()
        for uid in sorted(uids, key=int, reverse=True)[:limit]:
            status, data = client.uid("fetch", uid, "(FLAGS INTERNALDATE BODY.PEEK[HEADER.FIELDS (FROM SUBJECT)])")
            if status != "OK":
                raise RuntimeError("Der Mailkopf konnte nicht gelesen werden.")
            part = next((part for part in data if isinstance(part, tuple)), None)
            if part is None:
                continue
            metadata, raw = part
            header = BytesHeaderParser(policy=policy.default).parsebytes(raw)
            timestamp = imaplib.Internaldate2tuple(metadata)
            messages.append((
                format_timestamp(time.mktime(timestamp)) if timestamp else "Datum unbekannt",
                "gelesen" if b"\\Seen" in imaplib.ParseFlags(metadata) else "ungelesen",
                terminal_field(header.get("From"), "(unbekannt)", limit=75),
                terminal_field(header.get("Subject"), "(ohne Betreff)"),
            ))
    return len(uids), messages


def print_mailbox(db, args, practices, address, limit=5):
    if address != SEEKER and address not in practices:
        raise ValueError("Diese Adresse gehört zu keinem Testpostfach.")
    print(f"\nPostfachübersicht für {address}")
    try:
        password = seeker_password() if address == SEEKER else load_credentials(args.credentials, practices)[address]
        count, received = read_mailbox_summary(address, password, limit)
    except (OSError, imaplib.IMAP4.error, RuntimeError, ValueError):
        print("Posteingang momentan nicht abrufbar.")
        if address != SEEKER:
            for row in db.execute(
                "SELECT received, subject FROM incoming WHERE address=? ORDER BY received DESC LIMIT ?", (address, limit),
            ):
                print(f'  {format_timestamp(row["received"])} | lokal erfasst | {terminal_field(row["subject"], "(ohne Betreff)")}')
    else:
        print(f"Posteingang auf GreenMail · {count} Nachricht(en)")
        for when, status, sender, subject in received:
            print(f"  {when} | {status} | Von {sender} | {subject}")

    if address == SEEKER:
        if not db.execute("SELECT EXISTS(SELECT 1 FROM incoming)").fetchone()[0]:
            print("Postausgang · bisher keine von Praxen erfassten Anfragen")
        else:
            print("Postausgang · zuletzt bei den Praxen erfasste Anfragen")
            for row in db.execute("SELECT address, subject, received FROM incoming ORDER BY received DESC LIMIT ?", (limit,)):
                print(f'  {format_timestamp(row["received"])} | An {row["address"]} | {terminal_field(row["subject"], "(ohne Betreff)")}')
    else:
        totals = db.execute(
            "SELECT status, COUNT(*) AS total FROM outbox WHERE address=? GROUP BY status ORDER BY status", (address,),
        ).fetchall()
        counts = " · ".join(f'{row["total"]} {row["status"]}' for row in totals)
        print(f"Postausgang des Simulators · {counts or 'keine Nachrichten'}")
        for row in db.execute("""
            SELECT status, sent, due, scenario, expected, substr(message, 1, 8192) AS header
            FROM outbox WHERE address=? ORDER BY id DESC LIMIT ?
        """, (address, limit)):
            header = BytesHeaderParser(policy=policy.default).parsebytes(row["header"])
            expected = json.loads(row["expected"])
            parts = len(expected.get("anhaenge", [])) + len(expected.get("inline_bilder", []))
            attachments = f" | {parts} Datei(en)" if parts else ""
            subject = terminal_field(header.get("Subject"), row["scenario"])
            print(f'  {format_timestamp(row["sent"] or row["due"])} | {row["status"]} | An {SEEKER} | {subject}{attachments}')
    db.commit()


def empty_inbox(address, password):
    with imaplib.IMAP4(MAIL_HOST, 3143, timeout=8) as client:
        client.login(address, password)
        if "UIDPLUS" not in client.capabilities:
            raise RuntimeError("GreenMail meldet keine Unterstützung für gezieltes Löschen per UID.")
        if client.select("INBOX")[0] != "OK":
            raise RuntimeError("Posteingang konnte nicht geöffnet werden.")
        status, data = client.uid("search", None, "ALL")
        if status != "OK":
            raise RuntimeError("Posteingang konnte nicht durchsucht werden.")
        uids = data[0].split()
        for start in range(0, len(uids), 100):
            batch = b",".join(uids[start:start + 100])
            if client.uid("store", batch, "+FLAGS.SILENT", r"(\Deleted)")[0] != "OK":
                raise RuntimeError("Nachrichten konnten nicht zum Löschen markiert werden.")
            if client.uid("expunge", batch)[0] != "OK":
                raise RuntimeError("Löschen konnte nicht abgeschlossen werden.")
    return len(uids)


def seeker_password():
    if not SEEKER_PASSWORD.is_file() or SEEKER_PASSWORD.stat().st_mode & 0o077:
        raise ValueError("Die geschützte GreenMail-Passwortdatei für das Suchenden-Postfach fehlt oder ist zu offen.")
    return SEEKER_PASSWORD.read_text(encoding="utf-8-sig").strip()


def empty_all_inboxes(db, args, practices):
    print(f"\nAlle {len(practices)} Praxis-Posteingänge und der Posteingang von {SEEKER} werden endgültig geleert.")
    print("Noch nicht gesendete Antworten der geleerten Praxen werden abgebrochen.")
    if input("Zum endgültigen Löschen LOESCHEN eingeben: ").strip() != "LOESCHEN":
        print("Löschen abgebrochen.")
        return

    passwords = {**load_credentials(args.credentials, practices), SEEKER: seeker_password()}
    previous = worker_token(args.state)
    if previous == MAINTENANCE:
        print("Die Posteingänge werden bereits geleert.")
        return
    if previous is not None:
        stop_worker(args.state)
    acquired = False
    try:
        with args.state.with_suffix(".lock").open("a+") as lock:
            try:
                fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
            except BlockingIOError:
                print("Der Simulator ist noch beschäftigt. Es wurde nichts gelöscht.")
                return
            acquired = True
            lock.truncate(0)
            lock.write(MAINTENANCE)
            lock.flush()
            deleted = 0
            succeeded = 0
            cancelled = 0
            for address in (*practices, SEEKER):
                try:
                    count = empty_inbox(address, passwords[address])
                except (OSError, imaplib.IMAP4.error, RuntimeError) as error:
                    print(f"{address}: {error}")
                else:
                    deleted += count
                    succeeded += 1
                    print(f"{address}: {count} Nachricht(en) gelöscht.")
                    if address != SEEKER:
                        with db:
                            cancelled += db.execute(
                                "UPDATE outbox SET status='abgebrochen' WHERE address=? AND status='geplant'",
                                (address,),
                            ).rowcount
            print(f"{succeeded}/{len(passwords)} Posteingänge geleert, {deleted} Nachricht(en) gelöscht, "
                  f"{cancelled} geplante Antwort(en) abgebrochen.")
    finally:
        if acquired and previous is not None:
            start_worker(args)


def menu(db, args, practices):
    while True:
        print("\nPraxis-Simulator")
        print_overview(db, args.state)
        print(
            "\n 1  Einschalten"
            "\n 2  Ausschalten"
            "\n 3  Status, Rollen und letzte Aktivitäten"
            "\n 4  Neue Runde mit gemischten Rollen"
            "\n 5  Alle Posteingänge leeren (20 Praxen und Suchender)"
            "\n 6  Testprotokoll anzeigen"
            "\n 7  Postfachübersicht nach Mailadresse"
            "\n 8  Testanhänge für eine Praxis einstellen"
            "\n 0  Menü schließen"
        )
        choice = input("Auswahl: ").strip()
        try:
            if choice == "0":
                if worker_token(args.state) not in {None, MAINTENANCE}:
                    print("Der Simulator läuft im Hintergrund weiter. Ausschalten ist im Menü mit 2 möglich.")
                return
            if choice == "1":
                start_worker(args)
            elif choice == "2":
                stop_worker(args.state)
            elif choice == "3":
                print_status(db, practices)
                print_activity(db)
            elif choice == "4":
                number, seed = new_round(db, practices, None)
                print(f"Runde {number} erstellt (Seed {seed}).")
            elif choice == "5":
                empty_all_inboxes(db, args, practices)
            elif choice == "6":
                print_protocol(db)
            elif choice == "7":
                address = choose_account(practices, include_seeker=True)
                if address is not None:
                    print_mailbox(db, args, practices, address)
            elif choice == "8":
                choose_attachment_mode(db, practices)
            else:
                print("Bitte eine Nummer aus dem Menü eingeben.")
        except (OSError, ValueError, sqlite3.Error) as error:
            db.rollback()
            print(f"Simulator: {error}")


def main():
    parser = argparse.ArgumentParser(description="Lokaler Praxis-Simulator für GreenMail.")
    parser.add_argument("--csv", type=Path, default=HERE / "phantasie_rohdaten_greenmail.csv")
    parser.add_argument("--bausteine", type=Path, default=HERE / "antwortbausteine.json")
    parser.add_argument("--state", type=Path, default=HERE / "status/simulation.sqlite3")
    parser.add_argument("--credentials", type=Path, default=DEFAULT_CREDENTIALS)
    commands = parser.add_subparsers(dest="command")
    commands.add_parser("menue", help="interaktives Zahlenmenü öffnen (Standard)")
    commands.add_parser("zugangsdaten", help="GreenMail-Praxiszugänge aus stdin übernehmen")
    commands.add_parser("status", help="Rollen und Versandstatus anzeigen")
    commands.add_parser("protokoll", help="Erwartete Aussagen und Aufgaben als JSON-Zeilen ausgeben")
    mailbox = commands.add_parser("postfach", help="Postein- und Postausgang zu einer Testadresse anzeigen")
    mailbox.add_argument("adresse")
    attachments = commands.add_parser("anhaenge", help="Anhangmodus einer Praxis in der laufenden Runde setzen")
    attachments.add_argument("adresse")
    attachments.add_argument("modus", choices=ATTACHMENT_MODES)
    reset = commands.add_parser("neue-runde", help="Rollen zufällig neu verteilen")
    reset.add_argument("--seed", type=int, help="eine frühere Rollenverteilung wiederholen")
    start = commands.add_parser("start", help="Praxispostfächer überwachen")
    start.add_argument("--einmal", action="store_true", help="einen Durchlauf ausführen")
    start.add_argument("--sofort", action="store_true", help="Antworten ohne simulierte Wartezeit senden")
    args = parser.parse_args()

    try:
        os.umask(0o077)
        practices = load_practices(args.csv)
        if args.command == "zugangsdaten":
            import_credentials(practices, args.credentials)
            return 0
        db = open_state(args.state)
        try:
            if args.command in {None, "menue"}:
                if not sys.stdin.isatty():
                    raise ValueError("Für das Zahlenmenü ist ein interaktives Terminal erforderlich.")
                menu(db, args, practices)
            elif args.command == "neue-runde":
                number, seed = new_round(db, practices, args.seed)
                print(f"Runde {number} erstellt (Seed {seed}).")
            elif args.command == "status":
                print_status(db, practices)
            elif args.command == "protokoll":
                print_protocol(db)
            elif args.command == "postfach":
                print_mailbox(db, args, practices, args.adresse.strip().lower())
            elif args.command == "anhaenge":
                set_attachment_mode(db, practices, args.adresse.strip().lower(), args.modus)
            else:
                return run(db, args, practices)
        finally:
            db.close()
    except (KeyboardInterrupt, EOFError):
        print("\nTerminalansicht beendet. Der Rundenzustand bleibt gespeichert.")
    except (OSError, ValueError, sqlite3.Error, KeyError) as error:
        print(f"Simulator: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
