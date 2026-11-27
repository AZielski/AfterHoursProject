from playwright.sync_api import expect

from helpers.blazor import goto


def test_dashboard_shows_calcs(page_as):
    page = page_as("operator")
    goto(page, "/")
    for label in ["Otwarte alerty", "Czeka na decyzję", "Urządzenia online"]:
        expect(page.get_by_text(label)).to_be_visible()
        
    expect(page.locator("canvas")).to_have_count(3)
    assert page.console_errors == [], page.console_errors


def test_change_calcs_time(page_as):
    page = page_as("operator")
    goto(page, "/")
    btn = page.get_by_role("button", name="7 dni")
    btn.click()
    expect(btn).to_have_class(__import__("re").compile(r"btn-primary"))