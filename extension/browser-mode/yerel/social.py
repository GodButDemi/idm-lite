"""Only canonical, single-post URLs may be handed to the social video extractors."""
from dataclasses import dataclass
import re

SITES = {
    "x": ("X", "Twitter", re.compile(r"https://x\.com/[A-Za-z0-9_]{1,15}/status/([0-9]{1,20})")),
    "instagram": ("Instagram", "Instagram", re.compile(r"https://www\.instagram\.com/reel/([A-Za-z0-9_-]{1,32})/")),
    "tiktok": ("TikTok", "TikTok", re.compile(r"https://www\.tiktok\.com/@[A-Za-z0-9_][A-Za-z0-9_.]{0,23}/video/([0-9]{1,20})")),
}


@dataclass(frozen=True)
class Post:
    platform: str
    url: str

    def __post_init__(self):
        if (not isinstance(self.platform, str) or self.platform not in SITES
                or not isinstance(self.url, str) or not SITES[self.platform][2].fullmatch(self.url)):
            raise ValueError("Unsupported post URL")

    @property
    def label(self):
        return SITES[self.platform][0]

    @property
    def extractor(self):
        return SITES[self.platform][1]

    @property
    def code(self):
        return SITES[self.platform][2].fullmatch(self.url)[1]

    def matches(self, info):
        # X reports its own media ID and puts the original post ID in display_id.
        field = "display_id" if self.platform == "x" else "id"
        return (info.get("extractor_key") == self.extractor
                and info.get(field) == self.code
                and info.get("availability") in (None, "public")
                and info.get("live_status") in (None, "not_live", "was_live")
                and not info.get("is_live") and not info.get("is_drm"))
