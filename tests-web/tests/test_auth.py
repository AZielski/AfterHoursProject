import re
from playwright.sync_api import Page, expect

from conftest import keycloak_login
from helpers.blazor import goto


def test_unlogged_rerouted_to_keycloak(page: Page):
    page.goto("/")
    # Keycloak 26 redirects /protocol/openid-connect/auth straight to /login-actions/authenticate
    expect(page).to_have_url(
        re.compile(r"/realms/mobywatel-mock/(protocol/openid-connect/auth|login-actions/authenticate)")
    )
    expect(page.locator("#kc-login")).to_be_visible()


def test_bad_password_shows_error(page: Page):
    page.goto("/")
    keycloak_login(page, "anna.operator", "zle-haslo")
    # the error element id differs between Keycloak themes, so check the message itself
    expect(page.get_by_text(re.compile(r"Nieprawidłowa nazwa użytkownika lub hasło", re.I))).to_be_visible()


def test_operator_sees_dashboard(page_as):
    page = page_as("operator")
    goto(page, "/")
    expect(page.get_by_role("heading", name="Dashboard")).to_be_visible()


def test_resident_do_not_have_access_to_dashboard(page_as):
    page = page_as("resident")
    goto(page, "/zgloszenia")
    expect(page.get_by_text(re.compile(r"brak uprawnień|brak dostępu|nie masz uprawnień", re.I))).to_be_visible()