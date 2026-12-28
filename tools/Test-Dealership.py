"""Smoke test for a fresh, locally running Development demo instance."""
from concurrent.futures import ThreadPoolExecutor
from datetime import date, timedelta
from html import unescape
from http.cookiejar import CookieJar
import json
from pathlib import Path
import re
import sys
from urllib.error import HTTPError
from urllib.parse import urlencode, urlparse
from urllib.request import HTTPCookieProcessor, Request, build_opener
from uuid import uuid4


BASE = sys.argv[1].rstrip("/")
assert urlparse(BASE).hostname in ("127.0.0.1", "localhost"), "Use a local demo instance."
PASSWORD = "Test-Local-Only!123"
ADMIN = "gestion@example.test"
CUSTOMER = "pilote@example.test"
OTHER = "autre@example.test"


class Browser:
    def __init__(self):
        self.opener = build_opener(HTTPCookieProcessor(CookieJar()))

    def request(self, path, data=None, headers=None):
        payload = urlencode(data).encode() if isinstance(data, dict) else data
        try:
            response = self.opener.open(Request(BASE + path, payload, headers or {}), timeout=15)
        except HTTPError as failure:
            response = failure
        with response:
            return response.status, response.geturl(), response.read()

    def get(self, path):
        code, _, body = self.request(path)
        assert code == 200, (path, code, body[:300])
        return unescape(body.decode())

    def post(self, path, data, page=None, photo=None):
        page = page or self.get(path)
        token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', page)
        assert token, path
        data = dict(data, __RequestVerificationToken=token.group(1))
        headers = {}
        if photo is not None:
            boundary = uuid4().hex
            parts = [f'--{boundary}\r\nContent-Disposition: form-data; name="{key}"\r\n\r\n{value}\r\n'.encode()
                     for key, value in data.items()]
            parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="photo"; filename="essai.webp"\r\n'
                         f'Content-Type: image/webp\r\n\r\n'.encode())
            data = b''.join([*parts, photo, f'\r\n--{boundary}--\r\n'.encode()])
            headers["Content-Type"] = f"multipart/form-data; boundary={boundary}"
        status, _, body = self.request(path, data, headers)
        assert status == 200, (path, status, body[:300])
        return unescape(body.decode())


def option(page, label):
    for value, text in re.findall(r'<option\b[^>]*value="([^"]*)"[^>]*>([^<]*)</option>', page):
        if label in text:
            return value
    raise AssertionError(f"Option absente : {label}")


def sale_fields(page, sale):
    submission = re.search(r'name="SubmissionId"[^>]*value="([^"]+)"', page).group(1)
    price = re.search(r'<option value="' + str(sale["MotorcycleId"]) + r'"[^>]*data-price="([^"]+)"', page).group(1)
    return dict(sale, SubmissionId=submission, quotedPrice=price)


def link_id(page, prefix, text):
    for row in re.findall(r'<tr\b[^>]*>.*?</tr>', page, re.S):
        if text in row:
            match = re.search(r'href="' + re.escape(prefix) + r'/(\d+)"', row)
            if match:
                return match.group(1)
    raise AssertionError(f"Lien absent : {text}")


def submit_inquiry(browser, **fields):
    data = {"Inquiry." + key: value for key, value in fields.items()}
    data["Inquiry.ConsentToContact"] = "true"
    data["Inquiry.Type"] = "Disponibilité"
    return browser.post("/contact", data)


def register(browser, email, name):
    return browser.post("/Account/Register", {
        "FullName": name, "Phone": "0612345678", "Email": email,
        "Password": PASSWORD, "ConfirmPassword": PASSWORD
    })


guest, admin, customer, stranger = (Browser() for _ in range(4))
assert "Démonstration" in guest.get("/")
public_pages = {
    "/": "hero-title", "/motos": "stock", "/services": "team", "/contact": "contact"
}
for path, section in public_pages.items():
    page = guest.get(path)
    assert re.search(r'<a (?=[^>]*aria-current="page")(?=[^>]*href="' + path + r'")[^>]*>', page), path
    assert 'href="/le-showroom"' not in page, path
    assert f'id="{section}"' in page, path
    assert all(f'id="{other}"' not in page for other in public_pages.values() if other != section), path
    assert len(re.findall(r"<h1\b", page)) == 1, path
assert guest.request("/le-showroom")[0] == 404
invalid = guest.get("/motos?minPrice=bad")
assert 'value="bad"' in invalid and 'role="alert"' in invalid and 'class="bike-card"' not in invalid
assert guest.request("/api/motos?minPrice=bad")[0] == 400
assert guest.request("/api/motos?minPrice=500&maxPrice=100")[0] == 400
bad_inquiry = guest.post("/contact", {"Inquiry.Name": "Visiteur essai", "Inquiry.Phone": "0612345678"})
assert 'id="contact-form"' in bad_inquiry and "Votre accord est requis" in bad_inquiry
assert re.search(r'<form (?=[^>]*class="customer-inquiry-form")(?=[^>]*action="/contact")[^>]*>', bad_inquiry)
assert guest.request("/ClientPortal/Profile")[1].startswith(BASE + "/Account/Login")
assert guest.request("/acquisition")[0] == 404
assert "votre demande est bien reçue" in submit_inquiry(
    guest, Name="Visiteur essai", Phone="0612345678", Email=CUSTOMER, Message="Demande générale atelier"
)

assert "Vue d’ensemble" in admin.post("/Account/Setup", {
    "Email": ADMIN, "Password": PASSWORD, "ConfirmPassword": PASSWORD
})
dashboard = admin.get("/Home")
assert "Voir le catalogue" not in dashboard and dashboard.count('class="nav-icon"') == 8
assert dashboard.count('href="/Sales/Create"') == 1
assert 'aria-current="page"' in admin.get("/Account/Password")
settings = admin.get("/Settings")
assert 'readonly' in re.search(r'<input [^>]*name="Currency"[^>]*>', settings).group()
assert "devise est verrouillée" in admin.post("/Settings", {
    "Name": "Moto Mobi Nardo", "City": "Bouskoura", "PrimaryColor": "#ff6b00",
    "SecondaryColor": "#080808", "Currency": "EUR"
}, settings)
assert "DH" in admin.get("/Motorcycles")
assert "Mon espace" in register(customer, CUSTOMER, "Pilote essai")
dashboard = customer.get("/ClientPortal")
assert "Catalogue de motos" in dashboard and dashboard.count('class="nav-icon"') == 6
requests = customer.get("/ClientPortal/Requests")
assert "Aucune demande envoyée" in requests and requests.count('href="/contact#contact-form"') == 1
assert 'href="/Sales/Create"' not in requests
purchases = customer.get("/ClientPortal/Purchases")
assert "Aucun achat rattaché" in purchases and 'href="/ClientPortal/Profile#code"' in purchases
assert customer.request("/Customers")[0] == 403
assert customer.request("/Home")[0] == 403
customer.post("/Account/Logout", {}, customer.get("/ClientPortal"))
assert "Mon espace" in customer.post("/Account/Login", {"Email": CUSTOMER, "Password": PASSWORD})

assert "Marque enregistrée" in admin.post("/VehicleModels/SaveBrand", {"name": "Marque essai"}, admin.get("/VehicleModels"))
model_form = admin.get("/VehicleModels/Edit")
brand = option(model_form, "Marque essai")
assert "Modèle enregistré" in admin.post("/VehicleModels/Edit", {
    "MarqueId": brand, "Name": "Modèle essai", "EngineCc": 500
}, model_form)
vehicle_form = admin.get("/Motorcycles/Create")
model = option(vehicle_form, "Marque essai Modèle essai")
vehicle = {"ModeleMotoId": model, "Year": 2025, "MileageKm": 4200, "Price": "18000.50", "Stock": 1,
           "Category": "Moto", "Condition": "Occasion", "Description": "Fiche de vérification"}
assert "fiche distincte" in admin.post("/Motorcycles/Create", dict(vehicle, Stock=2), vehicle_form)
assert "deux décimales" in admin.post("/Motorcycles/Create", dict(vehicle, Price="18000.501"), vehicle_form)
photo = (Path(__file__).resolve().parents[1] / "wwwroot/img/showroom-hero-compact.webp").read_bytes()
assert "moto a été ajoutée" in admin.post("/Motorcycles/Create", dict(vehicle, Year=2024), vehicle_form, photo=photo)
temporary = next(item for item in json.loads(guest.request("/api/motos")[2]) if item["modele"] == "Modèle essai")
temp_id = temporary["id"]
delete_path = f"/Motorcycles/Delete/{temp_id}"
stock = admin.get("/Motorcycles")
assert f'action="{delete_path}"' in stock
revision = re.search(r'name="Revision"[^>]*value="([^"]+)"', admin.get(f"/Motorcycles/Edit/{temp_id}")).group(1)
assert guest.request(delete_path, {"revision": revision})[1].startswith(BASE + "/Account/Login")
assert customer.request(delete_path, {"revision": revision})[0] == 403
assert admin.request(delete_path, {"revision": revision})[0] == 400
assert "Moto ajoutée" in customer.post(f"/ClientPortal/SetFavorite/{temp_id}", {"saved": "true"}, customer.get("/motos"))
favorites = customer.get("/ClientPortal/Favorites")
assert "18.000,50" in favorites and "Disponible" in favorites
token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', favorites).group(1)
assert customer.request(f"/ClientPortal/SetFavorite/{temp_id}", {"__RequestVerificationToken": token})[0] == 400
assert "retirée du catalogue" in admin.post(f"/Motorcycles/SetArchived/{temp_id}", {"archived": "true"}, stock)
favorites = customer.get("/ClientPortal/Favorites")
assert "Retirée du catalogue" in favorites and "Envoyer une demande" not in favorites
archived = admin.get("/Motorcycles?archived=true")
assert "fiche a changé" in admin.post(delete_path, {"revision": revision}, archived)
current = re.search(r'name="revision" value="([^"]+)"', archived).group(1)
assert "supprimée définitivement" in admin.post(delete_path, {"revision": current}, archived)
assert admin.request(f"/Motorcycles/Edit/{temp_id}")[0] == 404
assert guest.request(temporary["photo"])[0] == 404
assert "Aucune moto enregistrée" in customer.get("/ClientPortal/Favorites")
sold_id = re.search(r'href="/Motorcycles/Edit/(\d+)"', admin.get("/Motorcycles?search=AGILITY")).group(1)
sold_edit = admin.get(f"/Motorcycles/Edit/{sold_id}")
sold_revision = re.search(r'name="Revision"[^>]*value="([^"]+)"', sold_edit).group(1)
assert "liée à une vente ou à une demande" in admin.post(
    f"/Motorcycles/Delete/{sold_id}", {"revision": sold_revision}, sold_edit
)
assert "moto a été ajoutée" in admin.post("/Motorcycles/Create", vehicle, vehicle_form, photo=photo)
catalog = json.loads(guest.request("/api/motos?minCc=400&maxPrice=19000")[2])
bike = next(entry for entry in catalog if entry["modele"] == "Modèle essai")
assert bike["cylindreeCc"] == 500 and bike["kilometrage"] == 4200
assert bike["prix"] == 18000.50
bike_id = bike["id"]
photo_url = bike["photo"]
with guest.opener.open(BASE + photo_url, timeout=15) as response:
    assert response.read() == photo
    photo_etag = response.headers["ETag"]
    assert "no-cache" in response.headers["Cache-Control"]
assert photo_etag and guest.request(photo_url, headers={"If-None-Match": photo_etag})[0] == 304
edit_url = f"/Motorcycles/Edit/{bike_id}"
photo_edit = admin.get(edit_url)
photo_revision = re.search(r'name="Revision"[^>]*value="([^"]+)"', photo_edit).group(1)
remove_photo = dict(vehicle, Id=bike_id, Revision=photo_revision, removePhoto="true")
assert "Choisissez de remplacer ou de retirer la photo." in admin.post(edit_url, remove_photo, photo_edit, photo=photo)
assert guest.request(photo_url)[2] == photo
assert "mises à jour" in admin.post(edit_url, remove_photo, photo_edit)
assert guest.request(photo_url, headers={"If-None-Match": photo_etag})[0] == 404
assert json.loads(guest.request(f"/api/motos/{bike_id}")[2])["photo"] is None
assert "CB125F" not in guest.get("/motos?modelId=" + model).split('<div class="bike-grid">')[1]
assert "Modèle essai" in guest.get("/motos?modelId=" + model)
assert guest.request("/?modelId=" + model)[1] == BASE + "/motos?modelId=" + model
assert re.search(r'<option (?=[^>]*selected="selected")(?=[^>]*value="' + str(bike_id) + r'")[^>]*>', guest.get(f"/contact?motorcycleId={bike_id}"))

favorite_catalog = f"/motos?modelId={model}"
favorite_result = customer.post(f"/ClientPortal/SetFavorite/{bike_id}",
    {"saved": "true", "returnUrl": favorite_catalog + "#stock"}, customer.get(favorite_catalog))
assert "Moto ajoutée à vos favoris" in favorite_result and "Dans mes favoris" in favorite_result
assert "Aucune moto enregistrée" in customer.post(
    f"/ClientPortal/SetFavorite/{bike_id}", {"saved": "false"}, customer.get("/ClientPortal/Favorites")
)
profile_page = customer.get("/ClientPortal/Profile")
profile_revision = re.search(r'name="Revision"[^>]*value="([^"]+)"', profile_page).group(1)
assert "coordonnées ont été mises à jour" in customer.post("/ClientPortal/Profile", {
    "FullName": "Pilote révisé", "Phone": "0622222222", "Email": CUSTOMER, "Address": "Adresse de vérification",
    "Revision": profile_revision,
}, profile_page)
assert "mot de passe a été modifié" in customer.post("/ClientPortal/Password", {
    "CurrentPassword": PASSWORD, "NewPassword": PASSWORD + "B", "ConfirmPassword": PASSWORD + "B"
})
assert "Vérification de demande client" in submit_inquiry(
    customer, MotorcycleId=bike_id, Message="Vérification de demande client"
)
stock = admin.get("/Motorcycles")
assert f'action="/Motorcycles/Delete/{bike_id}"' not in stock
revision = re.search(r'name="Revision"[^>]*value="([^"]+)"', admin.get(edit_url)).group(1)
assert "liée à une vente ou à une demande" in admin.post(f"/Motorcycles/Delete/{bike_id}", {"revision": revision}, stock)

lead_page = admin.get("/Leads?search=Visiteur+essai")
guest_inquiry_id = re.search(r'href="/Leads/Attach/(\d+)"', lead_page).group(1)
create_path = "/Customers/Create?inquiryId=" + guest_inquiry_id
assert f'action="{create_path}"' in admin.get(create_path)
attach = admin.post(create_path, {
    "FullName": "Client hors ligne essai", "Phone": "0612345678", "Email": CUSTOMER, "Address": "Adresse historique"
})
assert "client a été ajouté" in attach
offline_id = link_id(admin.get("/Customers"), "/Customers/Edit", "Client hors ligne essai")
assert re.search(r'<option (?=[^>]*selected="selected")(?=[^>]*value="' + offline_id + r'")[^>]*>', attach)
assert "rattachée à la fiche" in admin.post(f"/Leads/Attach/{guest_inquiry_id}", {
    "clientId": offline_id, "identityVerified": "true"
})
for status in ("En cours", "Contactée", "Convertie"):
    lead_page = admin.get("/Leads?search=Pilote")
    inquiry_id = re.search(r'name="id" value="(\d+)"', lead_page).group(1)
    revision = re.search(r'name="revision" value="([^"]+)"', lead_page).group(1)
    assert "demande a été mis à jour" in admin.post("/Leads/Update", {
        "id": inquiry_id, "status": status, "internalNote": "Note interne de vérification", "revision": revision
    }, lead_page)
history = customer.get("/ClientPortal/Requests")
assert history.count('href="/contact#contact-form"') == 1
assert "Convertie" in history and "Note interne de vérification" not in history
assert "Demande générale atelier" not in history

sale_input = {
    "MotorcycleId": bike_id, "CustomerId": offline_id, "Channel": "Showroom",
    "Quantity": 1, "SoldAt": date.today().isoformat(), "Discount": "0.50"
}
second_admin = Browser()
second_admin.post("/Account/Login", {"Email": ADMIN, "Password": PASSWORD})
sale_form_a = admin.get("/Sales/Create")
sale_form_b = second_admin.get("/Sales/Create")
quoted = sale_fields(sale_form_a, sale_input)
assert quoted["quotedPrice"] == "18000.50"
assert "prix actuel" in admin.post("/Sales/Create", dict(quoted, quotedPrice="17500.00"), sale_form_a)
assert "deux décimales" in admin.post("/Sales/Create", dict(quoted, Discount="0.005"), sale_form_a)
with ThreadPoolExecutor(2) as tasks:
    sales = [
        tasks.submit(actor.post, "/Sales/Create", sale_fields(form, sale_input), form)
        for actor, form in [(admin, sale_form_a), (second_admin, sale_form_b)]
    ]
    assert sum("a été enregistrée" in sale.result() for sale in sales) == 1
assert guest.request(f"/api/motos/{bike_id}")[0] == 404
assert "Modèle essai" in admin.get("/Home")
sale_id = link_id(admin.get("/Sales"), "/Sales/Invoice", "Marque essai Modèle essai")
assert customer.request(f"/Sales/DownloadInvoice/{sale_id}")[0] == 404
assert "Aucun achat rattaché" in customer.get("/ClientPortal/Purchases")

offline_page = admin.get(f"/Customers/Edit/{offline_id}")
issued = admin.post(f"/Customers/IssueHistoryCode/{offline_id}", {"identityVerified": "true"}, offline_page)
claim_code = re.search(r'<code class="history-code">([A-F0-9]{32})</code>', issued).group(1)
assert "historique a été rattaché" in customer.post("/ClientPortal/ClaimHistory", {"code": claim_code}, customer.get("/ClientPortal/Profile"))
assert "Demande générale atelier" in customer.get("/ClientPortal/Requests")
purchases = customer.get("/ClientPortal/Purchases")
assert "Modèle essai" in purchases and 'href="/ClientPortal/Profile#code"' in purchases
assert f'href="/Sales/Invoice/{sale_id}"' in purchases and f'href="/Sales/DownloadInvoice/{sale_id}"' in purchases
status, _, pdf = customer.request(f"/Sales/DownloadInvoice/{sale_id}")
assert status == 200 and pdf.startswith(b"%PDF-")
assert "Adresse historique" in customer.get(f"/Sales/Invoice/{sale_id}")
assert "Mon espace" in register(stranger, OTHER, "Autre pilote")
assert "déjà utilisé" in stranger.post("/ClientPortal/ClaimHistory", {"code": claim_code}, stranger.get("/ClientPortal/Profile"))
assert stranger.request(f"/Sales/Invoice/{sale_id}")[0] == 404
assert stranger.request(f"/Sales/DownloadInvoice/{sale_id}")[0] == 404

edit = admin.get(f"/Motorcycles/Edit/{bike_id}")
revision = re.search(r'name="Revision"[^>]*value="([^"]+)"', edit).group(1)
assert "déjà vendue" in admin.post(f"/Motorcycles/Edit/{bike_id}", dict(vehicle, Id=bike_id, Revision=revision), edit)
assert "mise" in admin.post(f"/Motorcycles/Edit/{bike_id}",
    dict(vehicle, Id=bike_id, Revision=revision, Price="22000", Stock=0), edit)
assert customer.request(f"/Sales/DownloadInvoice/{sale_id}")[2][:5] == b"%PDF-"
invoice = customer.get(f"/Sales/Invoice/{sale_id}")
assert "18.000,50" in invoice and "0,50" in invoice and "18.000,00" in invoice
assert "retirée du catalogue" in admin.post(f"/Motorcycles/SetArchived/{bike_id}", {"archived": "true"}, admin.get("/Motorcycles"))
assert "Modèle essai" in admin.get("/Motorcycles?archived=true")
assert customer.request(f"/Sales/Invoice/{sale_id}")[0] == 200
assert "stock a été restitué" in admin.post(f"/Sales/Cancel/{sale_id}", {}, admin.get("/Sales"))
assert "déjà annulée" in admin.post(f"/Sales/Cancel/{sale_id}", {}, admin.get("/Sales"))
assert guest.request(f"/api/motos/{bike_id}")[0] == 404
assert "FACTURE ANNULÉE" in customer.get(f"/Sales/Invoice/{sale_id}")
assert "réintégrée au catalogue" in admin.post(f"/Motorcycles/SetArchived/{bike_id}", {"archived": "false"},
                                                admin.get("/Motorcycles?archived=true"))
assert json.loads(guest.request(f"/api/motos/{bike_id}")[2])["quantiteDisponible"] == 1

customer_id = link_id(admin.get("/Customers"), "/Customers/Edit", "Pilote révisé")
sale_input["CustomerId"] = customer_id
edit = admin.get(edit_url)
revision = re.search(r'name="Revision"[^>]*value="([^"]+)"', edit).group(1)
new_stock = dict(vehicle, Id=bike_id, Revision=revision, Condition="Neuve", Stock=2, Price="22000.75")
assert "mises à jour" in admin.post(edit_url, new_stock, edit)
form = admin.get("/Sales/Create")
retry = sale_fields(form, sale_input)
assert "a été enregistrée" in admin.post("/Sales/Create", retry, form)
assert "déjà enregistrée" in admin.post("/Sales/Create", retry, form)
assert json.loads(guest.request(f"/api/motos/{bike_id}")[2])["quantiteDisponible"] == 1
latest = link_id(admin.get("/Sales"), "/Sales/Invoice", "Marque essai Modèle essai")
edit = admin.get(edit_url)
new_stock["Revision"] = re.search(r'name="Revision"[^>]*value="([^"]+)"', edit).group(1)
assert "mises à jour" in admin.post(edit_url, dict(new_stock, Stock=10000), edit)
assert "dépasserait" in admin.post(f"/Sales/Cancel/{latest}", {}, admin.get("/Sales"))
assert json.loads(guest.request(f"/api/motos/{bike_id}")[2])["quantiteDisponible"] == 10000
assert "FACTURE ANNULÉE" not in admin.get(f"/Sales/Invoice/{latest}")

today = date.today()
first = today.replace(day=1)
monday = today - timedelta(days=today.weekday())
if first < monday:
    before = admin.get("/Home")
    form = admin.get("/Sales/Create")
    earlier = sale_fields(form, dict(sale_input, SoldAt=first.isoformat()))
    assert "a été enregistrée" in admin.post("/Sales/Create", earlier, form)
    dashboard = admin.get("/Home")
    def revenue(page, label):
        amount = re.search(label + r'.*?<strong>([^<]+)', page).group(1)
        return int(amount.replace(".", "").replace(",", "").strip())
    assert revenue(dashboard, "CE MOIS-CI") - revenue(before, "CE MOIS-CI") == 2200025
    assert revenue(dashboard, "CETTE SEMAINE") == revenue(before, "CETTE SEMAINE")

assert "Compte suspendu" in admin.post(f"/Customers/SetAccountActive/{customer_id}", {"active": "false"},
                                     admin.get(f"/Customers/Edit/{customer_id}"))
assert customer.request("/ClientPortal/Profile")[1].startswith(BASE + "/Account/Login")
assert "Compte réactivé" in admin.post(f"/Customers/SetAccountActive/{customer_id}", {"active": "true"},
                                      admin.get(f"/Customers/Edit/{customer_id}"))
assert "Mon espace" in customer.post("/Account/Login", {"Email": CUSTOMER, "Password": PASSWORD + "B"})
print("Parcours validés : visiteur, comptes, demandes, favoris, stock, ventes concurrentes, factures et séparation des accès.")
