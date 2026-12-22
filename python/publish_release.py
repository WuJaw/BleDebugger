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
ASSET_NAME = 'BleDebugger.exe'

RELEASE_BODY = """蓝牙调试助手 BleDebugger v%s

本次发布（V1.0.0）主要内容：
- 蓝牙 BLE 设备扫描 / 连接 / 服务与特征值读写 / Notify 订阅
- Lua 脚本扩展（ble.* / tcp.* API），支持脚本热重载
- TCP 转发桥接、串口参数读写
- 独立运行日志：按连接分文件、按设备名隔离，实时落盘、崩溃不丢，出问题直接取日志分析
- 窗口标题栏与日志首行显示版本号，便于确认版本
- 全新应用图标（蓝牙主体 + 柴犬角标）

Windows x64 单文件版本，下载后直接运行 BleDebugger.exe。"""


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


def ensure_release(tag, version, token):
    url = 'https://api.github.com/repos/%s/releases' % REPO
    try:
        rel = api(urllib.request.Request(url, method='POST', data=json.dumps({
            'tag_name': tag,
            'name': 'BleDebugger v%s' % version,
            'body': RELEASE_BODY % version,
            'draft': False,
            'prerelease': False,
        }).encode('utf-8'), headers={'Content-Type': 'application/json'}), token)
        return rel['id'], True
    except RuntimeError as e:
        if 'HTTP 422' not in str(e):
            raise
    rel = api(urllib.request.Request(url + '/tags/' + tag), token)
    for a in rel.get('assets', []):
        api(urllib.request.Request('https://api.github.com/repos/%s/releases/assets/%s'
                                   % (REPO, a['id']), method='DELETE'), token)
        print('  已删除旧附件：%s' % a['name'])
    return rel['id'], False


def upload_asset(release_id, exe_path, token):
    size = os.path.getsize(exe_path)
    url = 'https://uploads.github.com/repos/%s/releases/%s/assets?name=%s' % (
        REPO, release_id, ASSET_NAME)
    with open(exe_path, 'rb') as f:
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
    rid, is_new = ensure_release(tag, version, token)
    print('  Release %s（%s），id=%s' % (tag, '新建' if is_new else '已存在，复用', rid))

    print('[2/2] 上传 exe…')
    a = upload_asset(rid, exe, token)
    print('  完成：%s' % a.get('browser_download_url'))

    print('\n发布成功。')
    print('Release 页面：https://github.com/%s/releases/tag/%s' % (REPO, tag))


if __name__ == '__main__':
    main()
