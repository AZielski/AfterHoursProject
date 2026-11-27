import os
import pathlib
import pytest
from playwright.sync_api import Browser, expect

from helpers.blazor import wait_for_blazor

WEB_URL = os.getenv("WEB_URL", "https://localhost:7225")
PASSWORD = os.getenv("TEST_PASSWORD", "Test123!")
AUTH_DIR = pathlib.Path(__file__).parent / ".auth"
RESULTS_DIR = pathlib.Path(__file__).parent / "test-results"

USERS = {
    "resident": "jan.kowalski",
    "operator": "anna.operator",
    "officer": "piotr.oficer",
    "admin": "admin",
}

expect.set_options(timeout=10_000)


@pytest.fixture(scope="session")
def browser_context_args(browser_context_args):
    return {
        **browser_context_args,
        "base_url": WEB_URL,
        "ignore_https_errors": True,
        "locale": "pl-PL",
        "timezone_id": "Europe/Warsaw",
    }


def keycloak_login(page, username: str, password: str = PASSWORD) -> None:
    page.locator("#username").fill(username)
    page.locator("#password").fill(password)
    page.locator("#kc-login").click()


@pytest.fixture(scope="session")
def storage_state_for(browser: Browser, browser_context_args):
    cache: dict[str, str] = {}

    def get(role: str) -> str:
        if role not in cache:
            AUTH_DIR.mkdir(exist_ok=True)
            path = AUTH_DIR / f"{role}.json"
            ctx = browser.new_context(**browser_context_args)
            page = ctx.new_page()
            page.goto("/")
            keycloak_login(page, USERS[role])
            page.wait_for_url(f"{WEB_URL}/**")
            wait_for_blazor(page)
            ctx.storage_state(path=str(path))
            ctx.close()
            cache[role] = str(path)
            
        return cache[role]

    return get


@pytest.hookimpl(hookwrapper=True)
def pytest_runtest_makereport(item, call):
    outcome = yield
    rep = outcome.get_result()
    setattr(item, f"rep_{rep.when}", rep)


@pytest.fixture
def page_as(browser: Browser, browser_context_args, storage_state_for, request):
    contexts = []

    def make(role: str):
        ctx = browser.new_context(**browser_context_args, storage_state=storage_state_for(role))
        ctx.tracing.start(screenshots=True, snapshots=True, sources=True)
        page = ctx.new_page()
        page.console_errors = []
        page.on("console", lambda m: m.type == "error" and page.console_errors.append(m.text))
        contexts.append((role, ctx))
        return page

    yield make

    failed = getattr(request.node, "rep_call", None) and request.node.rep_call.failed
    
    for role, ctx in contexts:
        if failed:
            RESULTS_DIR.mkdir(exist_ok=True)
            ctx.tracing.stop(path=str(RESULTS_DIR / f"{request.node.name}-{role}.zip"))
        else:
            ctx.tracing.stop()
        ctx.close()