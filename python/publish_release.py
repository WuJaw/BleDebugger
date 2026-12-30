# -*- coding: utf-8 -*-
"""
BleDebugger 一键发布到 GitHub Releases（只依赖标准库，不需要 gh CLI）。

用法：
  1) 先编译打包出 exe（见 release.bat）
  2) 命令行：python publish_release.py [exe路径]
  3) token 自动获取顺序：环境变量 GITHUB_TOKEN → git 凭据管理器 → 手动输入

Token 只在本机内存里用，不写入任何文件。
"""
import os, sys, json, re, getpass, subprocess, urllib.request, urllib.error

REPO = 'WuJaw/BleDebugger'
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
CSPROJ = os.path.join(ROOT, 'BleDebugger', 'BleDebugger.csproj')
DEFAULT_EXE = os.path.join(ROOT, 'BleDebugger.exe')
CLI_EXE = os.path.join(ROOT, 'BleDebuggerCli.exe')
ASSET_NAME = 'BleDebugger.exe'
CLI_ASSET_NAME = 'BleDebuggerCli.exe'

RELEASE_BODY = """蓝牙调试助手 BleDebugger v%s

本次发布主要内容：
- 新增原生命令行操作，支持 BLE 扫描、GATT 发现、读取、写入和通知。
- 移除内置脚本编辑器、执行引擎和基于脚本的 TCP 桥接。旧版 run 命令已移除。
- 改善 GUI 日志滚动和单文件打包时的日志初始化。

Windows x64 单文件版本，下载后直接运行 BleDebugger.exe（图形界面）或 BleDebuggerCli.exe（命令行）。"""


def token_from_git_credential():
    try:
        p = subprocess.run(['git', 'credential', 'fill'],
                           input='protocol=https\nhost=github.com\n\n',
                           stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                           universal_newlines=True)
        vals = {}
        for line in p.stdout.splitlines():
            if '=' in line:
                k, v = line.split('=', 1)
                vals[k.strip()] = v.strip()
        return vals.get('password', '')
    except Exception:
        return ''


def read_version():
    txt = open(CSPROJ, encoding='utf-8-sig').read()
    m = re.search(r'<Version>([^<]+)</Version>', txt)
    if not m:
        raise RuntimeError('在 csproj 里找不到 <Version>')
    return m.group(1).strip()


def api(req, token):
    req.add_header('Authorization', 'Bearer %s' % token)
    req.add_header('Accept', 'application/vnd.github+json')
    req.add_header('User-Agent', 'BleDebugger-publisher')
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            raw = r.read()
            return json.loads(raw.decode('utf-8')) if raw else None
    except urllib.error.HTTPError as e:
        body = e.read().decode('utf-8', 'replace')
        raise RuntimeError('GitHub API HTTP %s: %s' % (e.code, body[:300]))


def create_draft_release(tag, version, token):
    url = 'https://api.github.com/repos/%s/releases' % REPO
    rel = api(urllib.request.Request(url, method='POST', data=json.dumps({
        'tag_name': tag,
        'name': 'BleDebugger v%s' % version,
        'body': RELEASE_BODY % version,
        'draft': True,
        'prerelease': False,
    }).encode('utf-8'), headers={'Content-Type': 'application/json'}), token)
    return rel['id']


def upload_asset(release_id, file_path, token, asset_name=None):
    size = os.path.getsize(file_path)
    url = 'https://uploads.github.com/repos/%s/releases/%s/assets?name=%s' % (
        REPO, release_id, asset_name or ASSET_NAME)
    with open(file_path, 'rb') as f:
        data = f.read()
    req = urllib.request.Request(url, method='POST', data=data, headers={
        'Content-Type': 'application/octet-stream',
        'Content-Length': str(size),
    })
    req.add_header('Authorization', 'Bearer %s' % token)
    req.add_header('Accept', 'application/vnd.github+json')
    req.add_header('User-Agent', 'BleDebugger-publisher')
    try:
        with urllib.request.urlopen(req, timeout=300) as r:
            return json.loads(r.read().decode('utf-8'))
    except urllib.error.HTTPError as e:
        raise RuntimeError('上传失败 HTTP %s: %s' % (
            e.code, e.read().decode('utf-8', 'replace')[:300]))


def main():
    exe = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_EXE
    if not os.path.isfile(exe):
        raise SystemExit('找不到 exe：%s' % exe)
    version = read_version()
    tag = 'v%s' % version
    print('仓库：%s' % REPO)
    print('版本：%s（tag %s）' % (version, tag))
    print('附件：%s（%.1f MB）' % (os.path.basename(exe), os.path.getsize(exe) / 1048576.0))
    token = os.environ.get('GITHUB_TOKEN', '').strip()
    if token:
        print('Token 来源：环境变量 GITHUB_TOKEN')
    if not token:
        token = token_from_git_credential()
        if token:
            print('Token 来源：git 凭据管理器（免输入）')
    if not token:
        token = getpass.getpass('Token: ').strip()
    if not token:
        raise SystemExit('没有 token，已取消。')

    print('\n[1/2] 准备 Release…')
    rid = create_draft_release(tag, version, token)
    print('  Release %s 草稿 id=%s' % (tag, rid))

    print('[2/2] 上传 exe…')
    a = upload_asset(rid, exe, token)
    print('  完成：%s' % a.get('browser_download_url'))

    # 可选：同目录存在 BleDebuggerCli.exe 时一并上传（命令行版）
    cli_exe = os.path.join(os.path.dirname(os.path.abspath(exe)), CLI_ASSET_NAME)
    if os.path.isfile(cli_exe) and os.path.abspath(cli_exe) != os.path.abspath(exe):
        print('  上传命令行版：%s（%.1f MB）' % (CLI_ASSET_NAME, os.path.getsize(cli_exe) / 1048576.0))
        c = upload_asset(rid, cli_exe, token, CLI_ASSET_NAME)
        print('  完成：%s' % c.get('browser_download_url'))

    url = 'https://api.github.com/repos/%s/releases/%s' % (REPO, rid)
    api(urllib.request.Request(url, method='PATCH', data=b'{"draft":false}',
                              headers={'Content-Type': 'application/json'}), token)
    print('\n发布成功。')
    print('Release 页面：https://github.com/%s/releases/tag/%s' % (REPO, tag))


if __name__ == '__main__':
    main()
