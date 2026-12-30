// Recognize one post, never a feed or a generic URL supplied to the helper.
// Read the raw path so URL normalization cannot hide a different host or a
// traversal. Tracking parameters, fragments and share tokens stay in Chrome.
export function socialVideo(raw) {
  if (typeof raw !== "string" || /[\x00-\x20\\\x7f]/.test(raw)) return;
  const match = /^https:\/\/([a-z0-9.-]+)(\/[^?#]*)/i.exec(raw);
  if (!match) return;
  const [, host, path] = match;
  const site = host.toLowerCase();
  if (/^(?:(?:www|mobile)\.)?(?:x|twitter)\.com$/.test(site)) {
    // Never treat an explicit second video as the first video in a post.
    const post = /^\/(i\/web|[A-Za-z0-9_]{1,15})\/status\/([0-9]{1,20})(?:\/video\/1)?\/?$/.exec(path);
    if (!post) return;
    const user = post[1] === "i/web" ? "i" : post[1];
    return {platform:"x", label:"X", id:post[2], url:"https://x.com/"+user+"/status/"+post[2]};
  }
  if (/^(?:www\.)?instagram\.com$/.test(site)) {
    const reel = /^\/reels?\/([A-Za-z0-9_-]{1,32})\/?$/.exec(path);
    if (!reel) return;
    return {platform:"instagram", label:"Instagram Reels", id:reel[1],
      url:"https://www.instagram.com/reel/"+reel[1]+"/"};
  }
  if (/^(?:(?:www|m)\.)?tiktok\.com$/.test(site)) {
    const post = /^\/@([A-Za-z0-9_][A-Za-z0-9_.]{0,23})\/video\/([0-9]{1,20})\/?$/.exec(path);
    if (!post) return;
    return {platform:"tiktok", label:"TikTok", id:post[2],
      url:"https://www.tiktok.com/@"+post[1]+"/video/"+post[2]};
  }
}
