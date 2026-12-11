# VRC Asset Compresser

VRChat 向けアバター開発プロジェクト (Unity `2022.3.22f1`) で肥大化した `Assets/` フォルダの容量を安全に削減する Unity Editor 拡張です。  
シーン上の Hierarchy で参照されているアセット（および VRChat アップロードに必要な間接参照・スクリプト・シェーダー等）を自動保護し、未使用アセットを `.meta`（GUID）ごとプロジェクト外の ZIP へ退避します。必要に応じていつでも「まるごと復元」または「選んだファイル・フォルダだけ部分復元」をワンクリックで実行できます。

---

## 主な機能

- **VRChat アップロード安全保護**
  - アクティブシーン／全読み込みシーン／プロジェクト内全シーン／選択オブジェクト からの再帰的依存関係（Material / Texture / Animation / AnimatorController / ExpressionMenu / Prefab 等）を保護。
  - `.cs` / `.asmdef` / `.shader` / `.cginc` / `.hlsl` / `.dll` および `Editor/` / `Resources/` / `Plugins/` / `Packages/` を組み込み保護。
- **PNG 高圧縮・解像度縮小（大幅容量削減）**
  - **無劣化モード**（ZIP 圧縮）と **PNG 高圧縮モード**（見た目をほぼ損なわず RGB を JPEG 品質 90〜95 + Alpha 情報があれば別 PNG で格納し、復元時に元の PNG RGBA へ透過付きで自動再構築）。
  - **Normal Map 自動保護**：`.meta` (`textureType: 1`) や `_normal` / `_bump` 等の法線マップは高圧縮を除外し常に無劣化保存。
  - **PNG 最大解像度縮小**：`元のまま` / `2048px` / `1024px` / `512px`（4K テクスチャを 2K 等へリサイズして容量削減。復元時もその解像度で即時使用可能）。
- **柔軟なアーカイブ＆ワンクリック復元**
  - `実行ごとに 1 つの ZIP` または `Assets 直下フォルダごとに ZIP 分割` を切り替え可能。
  - 退避先フォルダはデフォルトでプロジェクトの親階層 `ArchivedAssets/`（`Assets` 外のため Unity に再インポートされず軽量化）。
  - ツリー表示 UI から **まるごと復元** も **特定フォルダ・単体ファイルのチェック復元** もワンクリック。
- **全プロジェクト一括適用 (`v0.3.0` 新機能)**
  - 「**一括適用 (全プロジェクト)**」タブから、VCC / ALCOM・Unity Hub・`VRChatProjects`・任意フォルダ配下の Unity プロジェクトを自動検出。
  - **ツールのみ一括導入・更新**：選択した複数プロジェクトへワンクリックで導入（UPM/VPM 導入済みプロジェクトは二重定義防止のため自動スキップ）。
  - **順番に一括自動圧縮**：選択プロジェクトへ最新ツールを導入・更新したあと、バックグラウンド (`Unity -batchmode -quit`) で順番に未使用アセットを自動スキャン＆圧縮（他 Unity で開いているロック中のプロジェクトや Unity 2022.3 未満は安全スキップ）。
- **日英 UI 切り替え**（デフォルト日本語 / 右上の `日本語 / EN` で即時切替）

---

## 導入方法（4通り）

### 方法 A: VCC / ALCOM（Custom Repository・推奨）
今後作成する新規アバタープロジェクトにもワンクリックで追加・バージョン更新できます。

1. VCC（または ALCOM）の **Settings → Packages → Add Repository** を開きます。
2. 以下の URL を貼り付けて追加します：
   ```text
   https://raw.githubusercontent.com/ryo-qwq/vrc-asset-compresser/main/vpm.json
   ```
3. 各プロジェクトの **Manage Project** から **VRC Asset Compresser** の `+` を押して追加します。
   - すでに `Assets/VrcAssetCompresser` へ手動/.unitypackage 導入済みのプロジェクトも、VCC が `legacyFolders` を認識して自動で安全に移行します。

### 方法 B: `.unitypackage` からインポート（単体プロジェクト向け）
1. [GitHub Releases](https://github.com/ryo-qwq/vrc-asset-compresser/releases) から最新の `VrcAssetCompresser-v0.3.0.unitypackage` をダウンロードします。
2. Unity エディタで対象プロジェクトを開き、`Assets → Import Package → Custom Package...`（または Project ウィンドウへドラッグ＆ドロップ）でインポートします。
   - まず 1 つのプロジェクトに入れて **「一括適用 (全プロジェクト)」タブ** を開けば、手元の残り全プロジェクトにも一括導入・一括圧縮できます。

### 方法 C: Unity Package Manager (UPM / Git URL)
Unity の **Window → Package Manager → `+` → Add package from git URL...** から以下を入力します：
```text
https://github.com/ryo-qwq/vrc-asset-compresser.git
```

### 方法 D: 手動フォルダコピー（インポートできない場合のフォールバック）
1. Releases から `VrcAssetCompresser-v0.3.0-AssetsFolder.zip` をダウンロードして解凍します。
2. 解凍された `VrcAssetCompresser` フォルダ（`.meta` 同梱）をそのままプロジェクトの `Assets/` 配下へコピーします。

---

## 使い方

1. Unity メニューから **Tools → VRC Asset Compresser** を開きます。
2. **スキャン & 圧縮** タブ：
   - 判定スコープ・ZIP まとめ方・PNG 圧縮モード・最大解像度を選び、**未使用アセットをスキャン** をクリックします。
   - 不要な候補・容量を確認し、**選択したアセットを ZIP 圧縮して退避** をクリックするとプロジェクト外の ZIP へ退避されます。
3. **復元** タブ：
   - 過去のアーカイブ一覧と容量・PNG 最適化内容が表示されます。**まるごと復元** または個別チェック後の **選択項目を復元** で即座に元通り復元できます。
4. **一括適用 (全プロジェクト)** タブ：
   - 自動検出された他プロジェクト（または追加フォルダ配下）をチェックし、**ツールのみ一括導入・更新** または **ツール導入＋順番に一括自動圧縮** を実行します。
   - 処理はバックグラウンドで順次進み、**現在のプロジェクト完了後に中断** ボタンで途中停止もできます。

---

## ライセンス

MIT License ([LICENSE](LICENSE))
