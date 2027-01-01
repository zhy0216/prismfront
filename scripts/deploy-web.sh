#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname -- "${BASH_SOURCE[0]}")/.."
output="$PWD/build/web"
project="${CLOUDFLARE_PAGES_PROJECT_NAME:-prismfront}"
branch="${CLOUDFLARE_PAGES_BRANCH:-main}"

usage() {
    cat <<'EOF'
用法  scripts/deploy-web.sh [--build-only | --deploy-only]

  默认构建官网和游戏并发布到 playprismfront.com（Cloudflare Workers）。
  --build-only   只构建并检查 build/web，无需 Cloudflare 账号
  --deploy-only  检查并上传已有的 build/web，跳过重新构建

如显式设置 CLOUDFLARE_PAGES_PROJECT_NAME 或 CLOUDFLARE_PAGES_BRANCH，
则沿用原有的 Pages 发布流程（默认项目 prismfront，默认分支 main）。
EOF
}

fail() { printf '%s\n' "$*" >&2; exit 1; }
[[ $# -le 1 ]] || { usage >&2; exit 2; }
case "${1:-}" in
    -h|--help) usage; exit 0 ;;
    ''|--build-only|--deploy-only) ;;
    *) usage >&2; exit 2 ;;
esac

command -v node >/dev/null || fail '请安装 Node.js 22 或更高版本。'
check_bundle() {
    node scripts/check-web.mjs "$@" || fail '网页版校验失败，请用 --build-only 重新构建。'
}

if [[ "${1:-}" != --deploy-only ]]; then
    # A project-local SDK can carry wasm-tools without changing the system SDK.
    if [[ -z "${DOTNET_ROOT:-}" && -x "$PWD/build/tooling/dotnet/dotnet" ]]; then
        export DOTNET_ROOT="$PWD/build/tooling/dotnet"
        export PATH="$DOTNET_ROOT:$PATH"
    fi
    command -v dotnet >/dev/null || fail "请安装 .NET 10 SDK 和 wasm-tools。"
    command -v gzip >/dev/null || fail "请安装 gzip。"
    mkdir -p build
    touch build/.gdignore
    work="$(mktemp -d "$PWD/build/.web.XXXXXXXX")"
    trap 'rm -r -- "$work"' EXIT
    trap 'exit 143' TERM

    # 只在独立的导出副本中更改纹理导入参数，保留桌面版的无损贴图和 .godot 缓存。
    cp -R assets data game net replays tests ui project.godot default_bus_layout.tres \
        export_presets.cfg Prismfront.sln web/global.json "$work/"
    # 每章插画独立请求，避免将整套故事背景塞进首屏资源包。
    touch "$work/assets/story/.gdignore"
    mkdir -p "$work/bot/profiles"
    cp bot/.gdignore bot/*.cs bot/Prismfront.Bot.csproj "$work/bot/"
    cp bot/profiles/*.json "$work/bot/profiles/"
    # 2dog 的前三段版本号对应 Godot SDK。只在导出副本里升级，桌面编辑器会重写不匹配的项目文件。
    web_sdk="$(sed -nE 's|.*<TwoDogVersion>([0-9]+[.][0-9]+[.][0-9]+)[.][0-9]+</TwoDogVersion>.*|\1|p' web/2dog.props)"
    [[ -n "$web_sdk" ]] || fail '无法从 web/2dog.props 确定 Godot SDK 版本。'
    sed -E "s|Godot[.]NET[.]Sdk/[0-9.]+|Godot.NET.Sdk/$web_sdk|" Prismfront.csproj >"$work/Prismfront.csproj"
    mkdir -p "$work/web/ai"
    cp -R web/.gdignore web/2dog.props web/Prismfront.Web.csproj web/Program.cs web/webgl-ids.js web/wwwroot "$work/web/"
    cp web/ai/{Prismfront.Web.Bot.csproj,Program.cs,worker.js} "$work/web/ai/"
    for texture in assets/*.png.import assets/*.webp.import assets/cards/*.png.import assets/heroes/*.webp.import; do
        # 网页版单张立绘和卡图最多 512 像素，头像最多 256 像素。
        # 四列卡图每格本就小于 512 像素，保留原尺寸。
        quality=0.88
        limit=0
        if [[ "$texture" == assets/cards/* ]]; then quality=0.80; fi
        case "$texture" in
            assets/cards/academy.png.import|assets/cards/council.png.import|assets/cards/khanate.png.import|assets/cards/wayfarers.png.import) limit=512 ;;
            assets/cards/outliers.png.import|assets/cards/pact.png.import|assets/cards/woodland.png.import|\
            assets/cards/orchard.png.import|assets/cards/seers.png.import|assets/cards/tempest.png.import|assets/cards/omens.png.import) ;;
            assets/cards/*) limit=1024 ;;
            assets/heroes/*) limit=512; quality=0.76 ;;
            assets/story-cast.webp.import) limit=640; quality=0.84 ;;
        esac
        sed -e 's|^compress/mode=0$|compress/mode=1|' \
            -e "s|^compress/lossy_quality=.*$|compress/lossy_quality=$quality|" \
            -e "s|^process/size_limit=0$|process/size_limit=$limit|" "$texture" > "$work/$texture"
    done

    printf '%s\n' '正在用 2dog 构建网页版，详细日志见 build/web-publish.log。'
    # 使用本机同版本编辑器预导入，避免 2dog 内嵌编辑器首次批量导入时崩溃。
    godot="${GODOT_BIN:-godot}"
    if [[ -z "${GODOT_BIN:-}" ]] && ! command -v godot >/dev/null; then
        for dir in /Applications "$HOME/Applications" "$HOME/Downloads"; do
            if [[ -x "$dir/Godot_mono.app/Contents/MacOS/Godot" ]]; then
                godot="$dir/Godot_mono.app/Contents/MacOS/Godot"
                break
            fi
        done
    fi
    editor_version="$("$godot" --version 2>/dev/null || true)"
    # Godot 4.8.0 的编辑器版本字符串以 4.8.stable 开头。
    if [[ "$editor_version" == "$web_sdk".* || "$editor_version" == "${web_sdk%.0}".stable.* ]]; then
        "$godot" --headless --path "$work" --import >build/web-import.log 2>&1 || {
            tail -n 20 build/web-import.log >&2
            fail 'Godot 资源导入失败，详见 build/web-import.log。'
        }
    fi
    # Avoid an ILLink 10.0.12 crash formatting diagnostics for empty sequence points.
    ai="$work/web/ai/AppBundle"
    if ! (cd "$work" && dotnet publish web/Prismfront.Web.csproj -c Release \
            -p:GodotTargetPlatform=web -p:DebugType=None --nologo &&
            dotnet publish web/ai/Prismfront.Web.Bot.csproj -c Release \
            -p:WasmAppDir="$ai" -p:DebugType=None --nologo) >build/web-publish.log 2>&1; then
        tail -n 40 build/web-publish.log >&2
        fail '网页版构建失败，详见 build/web-publish.log。首次构建请确认已安装 wasm-tools。'
    fi
    # 只发布浏览器需要的文件，排除构建标记、运行配置和重复的压缩副本。
    app="$work/web/AppBundle"
    bundle="$work/public"
    node scripts/build-site.mjs "$bundle"
    mkdir -p "$bundle/play/_framework" "$bundle/play/ai/_framework" "$bundle/play/story"
    cp assets/story/*.webp "$bundle/play/story/"
    cp "$app"/{index.html,diagnostics.js,diagnostic-details.mjs,bot.js,godot*.js,godot.wasm.gz,godot.pck.gz,twodog.sizes.json} "$bundle/play/"
    cp "$app"/_framework/{*.js,*.wasm.gz,*.dat.gz} "$bundle/play/_framework/"
    # emcc 的 include 注释含本地路径和随机导出目录。只保留文件名，避免影响版本标识。
    sed -E 's|^(// (end )?include: ).*/([^/]+\.js)$|\1\3|' "$app/_framework/dotnet.native.js" > "$bundle/play/_framework/dotnet.native.js"
    # The standalone worker has no 2dog precompression step.
    cp "$ai/worker.js" "$bundle/play/ai/"
    cp "$ai"/_framework/*.js "$bundle/play/ai/_framework/"
    for module in "$ai"/_framework/*.wasm; do
        gzip -9 -n -c "$module" > "$bundle/play/ai/_framework/$(basename "$module").gz"
    done
    check_bundle "$bundle" --stamp
    if [[ -e "$output" ]]; then mv "$output" "$work/previous"; fi
    mv "$bundle" "$output"
    printf '官网和网页版游戏已生成  %s\n' "$output"
    [[ "${1:-}" != --build-only ]] || exit 0
else
    check_bundle "$output"
fi

if command -v wrangler >/dev/null; then
    wrangler_cmd=(wrangler)
else
    command -v npx >/dev/null || fail '请安装 Wrangler 4 或提供 npx。'
    wrangler_cmd=(npx --yes wrangler@4.173.1)
fi

if [[ -z "${CLOUDFLARE_PAGES_PROJECT_NAME:-}" && -z "${CLOUDFLARE_PAGES_BRANCH:-}" ]]; then
    exec "${wrangler_cmd[@]}" deploy --config wrangler.jsonc
fi

projects="$("${wrangler_cmd[@]}" pages project list --json)" ||
    fail '无法列出 Cloudflare Pages 项目。请检查账号权限或运行 wrangler login --device，再用 --deploy-only 重试。'
exists="$(node -e '
    const projects = JSON.parse(require("node:fs").readFileSync(0, "utf8"));
    console.log(projects.some(p => (p["Project Name"] ?? p.name) === process.argv[1]));
' "$project" <<< "$projects")"
if [[ "$exists" == false ]]; then
    "${wrangler_cmd[@]}" pages project create "$project" --production-branch main --force
fi
"${wrangler_cmd[@]}" pages deploy "$output" --project-name "$project" --branch "$branch"
