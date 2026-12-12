const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');

const scripts = path.resolve(__dirname, '../unity/Assets/Scripts');
const source = name => fs.readFileSync(path.join(scripts, name), 'utf8');

test('the shared storage probe uses the destination Android volume and accepts unknown space', () => {
  const probe = source('ResourceStorage.cs');
  const platform = probe.match(/#if UNITY_ANDROID && !UNITY_EDITOR([\s\S]+?)#else([\s\S]+?)#endif/);
  assert.ok(platform);
  assert.match(platform[1], /new AndroidJavaObject\("android\.os\.StatFs",path\)/);
  assert.match(platform[1], /Call<long>\("getAvailableBytes"\)/);
  assert.doesNotMatch(platform[1], /DriveInfo|GetPathRoot/);
  assert.match(platform[2], /new DriveInfo\(Path\.GetPathRoot\(path\)\)/);
  assert.match(probe, /bytes>0\?bytes:long\.MaxValue/);
  assert.match(probe, /catch\(Exception\)\{return long\.MaxValue;\}/);
  const character = source('CharacterPackService.cs');
  const entrance = source('CharacterPackService.Entrance.cs');
  assert.match(character, /DownloadPayload\(foreground/);
  assert.match(entrance, /yield return DownloadPayload\(transfer/);
  assert.match(entrance, /ResourceStorage\.FreeBytes\(directory\)/);
  assert.match(source('WardrobePackService.cs'), /ResourceStorage\.FreeBytes\(Path\.GetDirectoryName\(final\)\)/);
});

test('Unity runtime sources are UTF-8 and contain no question-mark replacement text in string literals', () => {
  const decoder = new TextDecoder('utf-8', { fatal: true });
  for (const name of fs.readdirSync(scripts).filter(name => name.endsWith('.cs'))) {
    const contents = decoder.decode(fs.readFileSync(path.join(scripts, name)));
    assert.doesNotMatch(contents, /"(?:[^"\\\r\n]|\\.)*\?{3,}(?:[^"\\\r\n]|\\.)*"/, name);
    assert.doesNotMatch(contents, /\uFFFD/, name);
  }
  const packs = source('CharacterPackService.cs');
  for (const label of ['准备下载', '已取消，可继续', '已安装', '已安装，进场附件可稍后重试', '失败，可重试', '下载完成']) {
    assert.ok(packs.includes('"' + label + '"'), label);
  }
});
