import * as Mediabunny from './mediabunny.min.mjs';

// The handle must be a separate, temporary OPFS file. Only expose the result
// after the writer has committed and a new demuxer has validated the file.
export async function combineMedia(videoFile, audioFile, expectedSeconds, outputHandle, progress = () => {}, signal) {
  const M = Mediabunny, inputs = [];
  const invalid = () => { throw new Error("Video veya ses parçaları eksik, yinelenmiş ya da uyumsuz."); };
  if (!Number.isFinite(expectedSeconds) || expectedSeconds <= 0) invalid();
  const tolerance = Math.min(.5, .15 + expectedSeconds * .00002);
  const check = () => signal?.throwIfAborted();
  let output, writer, written = 0, last = 0;
  function open(file) {
    check();
    if (!file || file.size < 16) invalid();
    const input = new M.Input({source:new M.BlobSource(file), formats:[M.MP4,M.WEBM]});
    inputs.push(input);
    return input;
  }
  async function read(file, kind) {
    const tracks = await open(file).getTracks();
    if (tracks.length !== 1 || tracks[0].type !== kind) invalid();
    const track = tracks[0], codec = await track.getCodec();
    if (!(kind === "video" ? ["avc","vp9","vp8","av1"] : ["opus","aac"]).includes(codec)) invalid();
    const decoderConfig = await track.getDecoderConfig();
    if (!decoderConfig) invalid();
    const source = kind === "video" ? new M.EncodedVideoPacketSource(codec) : new M.EncodedAudioPacketSource(codec);
    return {track, codec, source, decoderConfig};
  }
  async function copy({track, source, decoderConfig}) {
    // Preserve decode order in the muxer. Sort only a small presentation window
    // to handle B-frames without retaining packet data or a full timestamp table.
    const clock = [];
    let end, previous, first = true;
    function advance() {
      const {t,d} = clock.shift();
      if (previous === undefined ? Math.abs(t) > tolerance :
          t <= previous || Math.abs(t - end) > .012) invalid();
      end = t + d;
      previous = t;
    }
    try {
      for await (const packet of new M.EncodedPacketSink(track).packets(undefined,undefined,{skipLiveWait:true})) {
        check();
        const t = packet.timestamp, d = packet.duration;
        if (!Number.isFinite(t) || !Number.isFinite(d) || d < 0 || d > .5 ||
            !packet.data.length || t > expectedSeconds + tolerance || (first && packet.type !== "key")) invalid();
        let i = clock.length;
        while (i && clock[i-1].t > t) i--;
        clock.splice(i, 0, {t,d});
        if (clock.length > 64) advance();
        await source.add(packet,first ? {decoderConfig} : undefined);
        first = false;
        if (track.type === "video" && performance.now() - last >= 200) {
          last = performance.now();
          progress(Math.min(.97, Math.max(0,end ?? 0) / expectedSeconds));
        }
      }
      while (clock.length) advance();
      if (first || Math.abs(end - expectedSeconds) > tolerance) invalid();
      return end;
    } finally { source.close(); }
  }
  try {
    check();
    progress(0);
    const video = await read(videoFile,"video");
    const audio = audioFile == null ? null : await read(audioFile,"audio");
    const width = await video.track.getDisplayWidth(), height = await video.track.getDisplayHeight();
    if (!(width > 0 && height > 0)) invalid();
    const webm = ["vp8","vp9"].includes(video.codec) && (!audio || audio.codec === "opus");
    const format = webm ? new M.WebMOutputFormat() : new M.Mp4OutputFormat({fastStart:"fragmented"});
    check();
    writer = (await outputHandle.createWritable()).getWriter();
    // StreamTarget closes its stream even when canceled. Commit the real writer
    // separately so a canceled transfer never commits a partial file.
    const target = new M.StreamTarget(new WritableStream({
      async write(chunk) {
        check();
        await writer.write(chunk);
        written = Math.max(written,chunk.position + chunk.data.byteLength);
      }
    }), {chunked:true, chunkSize:2*1024*1024});
    output = new M.Output({format,target});
    output.addVideoTrack(video.source);
    if (audio) output.addAudioTrack(audio.source);
    await output.start();
    const [vEnd,aEnd] = await Promise.all([copy(video),audio ? copy(audio) : null]);
    if (audio && Math.abs(vEnd-aEnd) > tolerance) invalid();
    check();
    await output.finalize();
    check();
    await writer.close();
    writer.releaseLock();
    writer = null;
    const file = await outputHandle.getFile();
    if (!written || file.size !== written) invalid();
    const verify = open(file);
    const v = await verify.getPrimaryVideoTrack(), a = await verify.getPrimaryAudioTrack();
    if (!v || await v.getCodec() !== video.codec || await v.getDisplayWidth() !== width ||
        await v.getDisplayHeight() !== height || (audio ? !a || await a.getCodec() !== audio.codec : a)) invalid();
    const duration = await verify.computeDuration(undefined,{skipLiveWait:true});
    if (!Number.isFinite(duration) || Math.abs(duration - expectedSeconds) > tolerance) invalid();
    check();
    progress(1);
    return {blob:new File([file],file.name,{type:format.mimeType}), extension:format.fileExtension.slice(1),
      width,height,duration,videoCodec:video.codec,audioCodec:audio?.codec ?? null};
  } finally {
    if (writer) {
      await writer.abort().catch(() => {});
      writer.releaseLock();
    }
    if (output?.state === "started") await output.cancel().catch(() => {});
    for (const input of inputs) input.dispose();
  }
}
