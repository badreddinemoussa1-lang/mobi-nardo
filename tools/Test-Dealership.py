"""Smoke test for a fresh, locally running Development demo instance."""
from concurrent.futures import ThreadPoolExecutor
from datetime import date
from html import unescape
from http.cookiejar import CookieJar
import json
import re
import sys
from urllib.error import HTTPError
from urllib.parse import urlencode, urlparse
from urllib.request import HTTPCookieProcessor, build_opener


BASE = sys.argv[1].rstrip("/")
assert urlparse(BASE).hostname in ("127.0.0.1", "localhost"), "Use a local demo instance."
PASSWORD = "Test-Local-Only!123"
ADMIN = "gestion@example.test"
CUSTOMER = "pilote@example.test"
OTHER = "autre@example.test"


class Browser:
    def __init__(self):
        self.opener = build_opener(HTTPCookieProcessor(CookieJar()))

    def request(self, path, data=None):
        payload = urlencode(data).encode() if data is not None else None
        try:
            response = self.opener.open(BASE + path, payload, timeout=15)
        except HTTPError as failure:
            response = failure
        with response:
            return response.status, response.geturl(), response.read()

    def get(self, path):
        code, _, body = self.request(path)
        assert code == 200, (path, code, body[:300])
        return unescape(body.decode())

    def post(self, path, data, page=None):
        page = page or self.get(path)
        token = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', page)
        assert token, path
        status, _, body = self.request(path, dict(data, __RequestVerificationToken=token.group(1)))
        assert status == 200, (path, status, body[:300])
        return unescape(body.decode())


def option(page, label):
    for value, text in re.findall(r'<option\b[^>]*value="([^"]*)"[^>]*>([^<]*)</option>', page):
        if label in text:
            return value
    raise AssertionError(f"Option absente : {label}")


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
    return browser.post("/Showroom/SubmitInquiry", data, browser.get("/"))


def register(browser, email, name):
    return browser.post("/Account/Register", {
        "FullName": name, "Phone": "0612345678", "Email": email,
        "Password": PASSWORD, "ConfirmPassword": PASSWORD
    })


guest, admin, customer, stranger = (Browser() for _ in range(4))
assert "Démonstration" in guest.get("/")
assert guest.request("/ClientPortal/Profile")[1].startswith(BASE + "/Account/Login")
assert guest.request("/acquisition")[0] == 404
assert "votre demande est bien reçue" in submit_inquiry(
    guest, Name="Visiteur essai", Phone="0612345678", Email=CUSTOMER, Message="Demande générale atelier"
)

assert "Vue d’ensemble" in admin.post("/Account/Setup", {
    "Email": ADMIN, "Password": PASSWORD, "ConfirmPassword": PASSWORD
})
assert "Mon espace" in register(customer, CUSTOMER, "Pilote essai")
assert "Aucune demande envoyée" in customer.get("/ClientPortal/Requests")
assert "Aucun achat rattaché" in customer.get("/ClientPortal/Purchases")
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
vehicle = {"ModeleMotoId": model, "Year": 2025, "MileageKm": 4200, "Price": "18000", "Stock": 1,
           "Category": "Moto", "Condition": "Occasion", "Description": "Fiche de vérification"}
assert "fiche distincte" in admin.post("/Motorcycles/Create", dict(vehicle, Stock=2), vehicle_form)
assert "moto a été ajoutée" in admin.post("/Motorcycles/Create", vehicle, vehicle_form)
catalog = json.loads(guest.request("/api/motos?minCc=400&maxPrice=19000")[2])
bike = next(entry for entry in catalog if entry["modele"] == "Modèle essai")
assert bike["cylindreeCc"] == 500 and bike["kilometrage"] == 4200
bike_id = bike["id"]
assert "Honda" not in guest.get("/?modelId=" + model)
assert "Modèle essai" in guest.get("/?modelId=" + model)

assert "Modèle essai" in customer.post(f"/ClientPortal/SetFavorite/{bike_id}", {"saved": "true"}, customer.get("/"))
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

assert "client a été ajouté" in admin.post("/Customers/Create", {
    "FullName": "Client hors ligne essai", "Phone": "0612345678", "Email": CUSTOMER, "Address": "Adresse historique"
})
offline_id = link_id(admin.get("/Customers"), "/Customers/Edit", "Client hors ligne essai")
lead_page = admin.get("/Leads?search=Visiteur+essai")
guest_inquiry_id = re.search(r'href="/Leads/Attach/(\d+)"', lead_page).group(1)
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
assert "Convertie" in history and "Note interne de vérification" not in history
assert "Demande générale atelier" not in history

sale_input = {
    "MotorcycleId": bike_id, "CustomerId": offline_id, "Channel": "Showroom",
    "Quantity": 1, "SoldAt": date.today().isoformat(), "Discount": "0"
}
second_admin = Browser()
second_admin.post("/Account/Login", {"Email": ADMIN, "Password": PASSWORD})
sale_form_a = admin.get("/Sales/Create")
sale_form_b = second_admin.get("/Sales/Create")
with ThreadPoolExecutor(2) as tasks:
    sales = [
        tasks.submit(actor.post, "/Sales/Create", sale_input, form)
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
assert "Modèle essai" in customer.get("/ClientPortal/Purchases")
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
assert "18.000,00" in customer.get(f"/Sales/Invoice/{sale_id}")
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
assert "Compte suspendu" in admin.post(f"/Customers/SetAccountActive/{customer_id}", {"active": "false"},
                                     admin.get(f"/Customers/Edit/{customer_id}"))
assert customer.request("/ClientPortal/Profile")[1].startswith(BASE + "/Account/Login")
assert "Compte réactivé" in admin.post(f"/Customers/SetAccountActive/{customer_id}", {"active": "true"},
                                      admin.get(f"/Customers/Edit/{customer_id}"))
assert "Mon espace" in customer.post("/Account/Login", {"Email": CUSTOMER, "Password": PASSWORD + "B"})
print("Parcours validés : visiteur, comptes, demandes, favoris, stock, ventes concurrentes, factures et séparation des accès.")
