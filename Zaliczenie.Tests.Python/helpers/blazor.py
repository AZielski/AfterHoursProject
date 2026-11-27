from playwright.sync_api import Page


def wait_for_blazor(page: Page, timeout: int = 15_000) -> None:
    """Wait, untill Blazor will be interactive."""
    page.wait_for_selector("body[data-blazor-ready='true']", state="attached", timeout=timeout)


def goto(page: Page, path: str) -> None:
    page.goto(path)
    wait_for_blazor(page)