import pytest
from playwright.sync_api import Playwright, expect

from helpers.api import api_as, create_report, wait_for_classification
from helpers.blazor import goto


@pytest.fixture
def pending_item(playwright: Playwright):
    resident = api_as(playwright, "jan.kowalski")
    officer = api_as(playwright, "piotr.oficer")
    report_id = create_report(resident)
    item = wait_for_classification(officer, report_id)
    yield item
    resident.dispose()
    officer.dispose()


def open_report_queue(page) -> None:
    """The queue shows at most 200 items sorted by threat level, so IoT tracks (levels 3-4)
    can push a fresh report out of the unfiltered list. Filter to reports, as the API helper does."""
    goto(page, "/klasyfikacja")
    first_item = page.locator("[data-testid^='cq-item-']").first

    # The circuit can be up a moment before the page's event handlers are attached,
    # so a change made too early is lost. Repeat until the list really switches to reports.
    for _ in range(10):
        page.get_by_test_id("source-filter").select_option("report")
        try:
            expect(first_item).to_contain_text("Zgłoszenie nr", timeout=1_000)
            return
        except AssertionError:
            continue

    expect(first_item).to_contain_text("Zgłoszenie nr")


@pytest.mark.slow
def test_officer_changes_ai_threat_level_with_description(page_as, pending_item):
    page = page_as("officer")
    open_report_queue(page)

    item = page.get_by_test_id(f"cq-item-{pending_item['id']}")
    expect(item).to_be_visible()
    item.click()

    level = 1 if pending_item["aiLevel"] != 1 else 0
    page.get_by_test_id(f"level-{level}").click()

    submit = page.get_by_test_id("submit-review")
    expect(submit).to_be_disabled()
    expect(page.get_by_text("wymaga uzasadnienia")).to_be_visible()

    page.get_by_test_id("justification").fill("Test E2E: to ptak, nie dron.")
    expect(submit).to_be_enabled()
    submit.click()

    expect(item).to_have_count(0)

    page.get_by_role("button", name="Ocenione").click()
    expect(page.get_by_test_id(f"cq-item-{pending_item['id']}")).to_be_visible()


@pytest.mark.slow
def test_two_officers_cannot_rate_the_same_position(page_as, pending_item):
    first, second = page_as("officer"), page_as("admin")
    for p in (first, second):
        open_report_queue(p)
        p.get_by_test_id(f"cq-item-{pending_item['id']}").click()

    first.get_by_test_id("submit-review").click()
    expect(second.get_by_text("innego oficera")).to_be_visible()