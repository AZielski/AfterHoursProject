import re
import pytest
from playwright.sync_api import expect

from helpers.blazor import goto

MENU = [
    ("operator", ["Dashboard", "Sytuacja powietrzna", "Zgłoszenia"], ["Klasyfikacja", "Użytkownicy"]),
    ("officer", ["Dashboard", "Klasyfikacja"], ["Użytkownicy"]),
    ("admin", ["Użytkownicy"], []),
]


@pytest.mark.parametrize("role,visible,hidden", MENU)
def test_menu_depends_on_role(page_as, role, visible, hidden):
    page = page_as(role)
    goto(page, "/")
    nav = page.get_by_role("navigation")
    
    for name in visible:
        expect(nav.get_by_role("link", name=name, exact=True)).to_be_visible()
        
    for name in hidden:
        expect(nav.get_by_role("link", name=name, exact=True)).to_have_count(0)


@pytest.mark.parametrize("role,url", [
    ("operator", "/klasyfikacja"),
    ("operator", "/uzytkownicy"),
    ("officer",  "/uzytkownicy"),
])
def test_writing_address_to_not_omit_rolecheck(page_as, role, url):
    page = page_as(role)
    goto(page, url)
    expect(page.get_by_text(re.compile(r"brak uprawnień|brak dostępu|nie masz uprawnień", re.I))).to_be_visible()