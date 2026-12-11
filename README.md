# VRC Asset Compresser

VRChat アバター向け Unity プロジェクト（**Unity 2022.3.22f1** 対応）で、Hierarchy から使用されていない `Assets/` 内のファイルを **`.meta`（GUID）ごと安全に ZIP 圧縮・退避**し、**ワンクリックで全体復元・部分復元**できる Unity Editor 拡張パッケージです。

---

## 主な特徴

- **VRChat SDK アップロード破損を防止する安全設計**
  - 開いているシーンの Hierarchy（非アクティブ GameObject 含む）の全コンポーネントを `EditorUtility.CollectDependencies` と `SerializedObject` の両方で走査し、`AssetDatabase.GetDependencies` による再帰追跡を組み合わせて間接参照（Prefab / FBX / Material / Texture / AnimatorController / AnimationClip / VRCExpressionsMenu / VRCExpressionParameters / Modular Avatar・VRCFury 等）をすべて保護します。
  - **コンパイル・シェーダー・VRCSDK 必須ファイルは自動保護**：`.cs`, `.dll`, `.asmdef`, `.shader`, `.hlsl`, `.cginc`, `.shadergraph`, `.uxml`, `.uss`, `Editor/`, `Resources/`, `StreamingAssets/`, `Plugins/`, `Gizmos/`, `VRCSDK/` 等は圧縮候補から自動除外されます。
  - ユーザー独自の除外フォルダ・除外拡張子・最小ファイルサイズ設定も追加できます。
- **PNG 高圧縮モード & 最大解像度縮小（v0.2.0 新機能）**
  - **PNG 高圧縮モード**：ZIP だけでは縮みにくい未使用 `.png` テクスチャを、高画質 JPEG RGB（既定品質 92）＋透過アルファ用 PNG に内部変換して大幅削減します。Normal Map（法線マップ）は `.meta` の `textureType: 1` および `_Normal` 等から自動判別して無劣化保護し、サイズが減らない画像は元の PNG をそのまま保持します。ワンクリック復元時は自動で元の `.png` ＋ `.meta` に再構築されます。
  - **PNG 最大解像度の縮小（4K→2K / 1K / 512px）**：4K 等の高解像度な未使用 PNG をアスペクト比維持・透過フリンジ防止のリサイザーで縮小して保存できます（無劣化モードとの併用も可能）。
- **2 通りの ZIP まとめ方を切り替え可能**
  - **実行ごとに 1 つの ZIP** にまとめる
  - **フォルダごとに ZIP 分割**（`Assets/` 直下のトップフォルダ単位で分割）
- **`.meta`（GUID）保持 ＆ ワンクリック復元（全体 / 部分）**
  - 退避先は `Assets/` の外（プロジェクト直下の `ArchivedAssets/`）なので、Unity の再インポートや VRChat ビルドに影響しません。
  - 復元タブから **「まるごと復元」** またはツリーで選んだ **「選択項目（ファイル／フォルダ）だけ復元」** をワンクリック実行でき、元のパス＋元の `.meta`（GUID）＋削除された空フォルダの `.meta` まで復元して `AssetDatabase.Refresh()` します。
  - **手動解凍にも対応**（通常ファイル・無劣化縮小 PNG は ZIP 内の `Assets/...` 階層に直接格納。PNG 高圧縮モードで変換されたファイルはツールのワンクリック復元で `.png` に自動再構築されます）。
- **トランザクション的な安全圧縮**
  - 一時 ZIP を作成して全エントリの整合性検証に成功してから初めて元ファイルを削除するため、途中でエラーが起きても元の `Assets/` は一切失われません。
- **日本語 / English UI 切替対応**

---

## 導入方法

### 方法 1：Unity Package Manager (UPM) で導入（おすすめ）

1. Unity で **Window > Package Manager** を開く
2. 左上の **`+`** ボタン → **`Add package from git URL...`** を選択
3. 以下の URL を入力して **Add** をクリック：

```text
https://github.com/ryo-qwq/vrc-asset-compresser.git
```

### 方法 2：`.unitypackage` で導入

1. このリポジトリの [`Dist~/VrcAssetCompresser-v0.2.1.unitypackage`](Dist~/VrcAssetCompresser-v0.2.1.unitypackage)（または [GitHub Releases](https://github.com/ryo-qwq/vrc-asset-compresser/releases/latest) の Assets）をダウンロード
2. **Unity エディタ本体を開いた状態**で、上部メニュー **Assets > Import Package > Custom Package...**（または Unity の Project ウィンドウへドラッグ＆ドロップ）からインポート（`Assets/VrcAssetCompresser/` に展開されます）

> **注意（UPM との併用禁止）**：すでに同じプロジェクトへ「方法 1（UPM / Git URL）」で導入済みの場合は、重複エラーを防ぐため `.unitypackage` を重ねて入れず、Package Manager から **Update** を押すか、先に UPM 版を **Remove** してから `.unitypackage` をインポートしてください。

### 方法 3：フォルダコピー用 ZIP（`Couldn't decompress package` が出る場合の回避策）

Windows のユーザー名やダウンロードフォルダのパスに日本語が含まれていると、Unity が `.unitypackage` を開く際に `Couldn't decompress package` エラーになる場合があります。その場合はファイルを `C:\Temp\` 等（半角英数字のみのパス）へ移動してからインポートするか、以下のフォルダ版をご利用ください：

1. [`Dist~/VrcAssetCompresser-v0.2.1-AssetsFolder.zip`](Dist~/VrcAssetCompresser-v0.2.1-AssetsFolder.zip) をダウンロードして展開
2. 中の **`VrcAssetCompresser` フォルダ**（可能であれば `VrcAssetCompresser.meta` も一緒）を、Unity プロジェクトの **`Assets/` 直下** へコピー

---

## 使い方

1. Unity 上部メニューから **`Tools > VRC Asset Compresser`** を開きます。
2. **「スキャン & 圧縮」タブ**：
   - 使用中判定の基準（デフォルト：`現在のシーンの Hierarchy 全体`）、ZIP のまとめ方（`1つのZIP` / `フォルダごとに分割`）、**PNG 画像の圧縮モード**（`無劣化` / `PNG 高圧縮`）、**PNG 最大解像度の縮小**（`元のまま` / `2048px` / `1024px` / `512px`）を選びます。
   - **「未使用アセットをスキャン」** をクリックして候補一覧と拡張子別の容量内訳を確認します。
   - 残したいファイルがあればチェックを外し（`Ping` ボタンで Project ウィンドウ上の位置も確認可能）、**「選択したアセットを ZIP 圧縮して退避」** をクリックします。
3. **「復元 (Restore)」タブ**：
   - 作成されたアーカイブ一覧が表示されます。
   - **「まるごと復元」** で全ファイルをワンクリック復元できます。
   - **「中身を見る / 部分復元」** を開いてフォルダやファイルを選び、**「選択項目を復元」** で必要なファイルだけワンクリック復元できます。
4. **「設定」タブ**：
   - 表示言語（日本語 / English）、保存フォルダ、ZIP 圧縮レベル、PNG 高圧縮 JPEG 品質（60〜98）、Normal Map 保護、空フォルダ整理、まるごと復元後の ZIP 自動削除、追加の除外フォルダ・拡張子を設定できます（設定は `ProjectSettings/VrcAssetCompresserSettings.json` に保存されます）。

> **はじめて使う前のヒント**：初回テスト時は、念のためプロジェクトのバックアップ（またはコピー）で動作確認のうえ、VRChat SDK のアップロード画面にエラーが出ないことを確認してから本番プロジェクトで運用することをおすすめします。

---

## 開発・テスト・パッケージ生成

このリポジトリは Unity UPM の仕様に従い、テストやビルドスクリプトを `~` 付きフォルダ（`Tests~/`, `Tools~/`, `Dist~/`）に配置しているため、UPM 導入時に Unity プロジェクトへ不要なファイルがインポートされません。

```bash
# C# 9.0 コンパイル検証 & 自動テスト実行
dotnet run --project Tests~/VrcAssetCompresser.Tests/VrcAssetCompresser.Tests.csproj

# .meta 同期 & .unitypackage 生成・検証
python3 Tools~/build_unitypackage.py
```

---

## License

MIT License — see [LICENSE](LICENSE).
