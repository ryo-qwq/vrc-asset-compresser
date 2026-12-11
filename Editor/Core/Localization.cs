using System.Collections.Generic;

namespace VrcAssetCompresser.Core
{
    public static class Localization
    {
        private static readonly Dictionary<string, string> Ja = new Dictionary<string, string>
        {
            { "window.title", "VRC Asset Compresser" },
            { "tab.scan", "スキャン & 圧縮" },
            { "tab.restore", "復元 (Restore)" },
            { "tab.settings", "設定" },
            { "tab.batch", "一括適用 (全プロジェクト)" },

            { "scan.scope", "使用中アセットの判定基準" },
            { "scan.scope.active", "現在のシーンの Hierarchy 全体 (推奨)" },
            { "scan.scope.loaded", "開いている全シーンの Hierarchy" },
            { "scan.scope.allScenes", "プロジェクト内の全シーン (.unity)" },
            { "scan.scope.selected", "Hierarchy で選択中のオブジェクトのみ" },

            { "scan.splitMode", "ZIP のまとめ方" },
            { "scan.splitMode.single", "実行ごとに 1 つの ZIP にまとめる" },
            { "scan.splitMode.folder", "フォルダごとに ZIP 分割 (Assets 直下単位)" },

            { "scan.pngMode", "PNG 画像の圧縮モード" },
            { "scan.pngMode.lossless", "無劣化（そのまま圧縮・高速）" },
            { "scan.pngMode.lossy", "PNG 高圧縮（見た目ほぼ劣化なし・大幅削減）" },

            { "scan.maxRes", "PNG 最大解像度の縮小" },
            { "scan.maxRes.original", "元のまま（縮小しない）" },
            { "scan.maxRes.2048", "最大 2048px (4K→2K 縮小)" },
            { "scan.maxRes.1024", "最大 1024px (1K 縮小)" },
            { "scan.maxRes.512", "最大 512px" },

            { "scan.button", "未使用アセットをスキャン" },
            { "scan.infoBanner", "VRChat アップロード破損防止のため、Hierarchy からの間接参照（Material/Texture/Animator/ExpressionMenu/Prefab等）およびコード・シェーダー・Editor/Resources/Plugins 等は自動保護されます。" },
            { "scan.noResult", "「未使用アセットをスキャン」を押すと、安全に圧縮・退避できる候補を一覧表示します。" },
            { "scan.emptyUnused", "圧縮候補となる未使用アセットは見つかりませんでした。" },

            { "scan.summary", "総アセット: {0}件 / 使用中・保護: {1}件 / 圧縮候補: {2}件 ({3})" },
            { "scan.selectedSummary", "チェック済み: {0}件 ({1})" },
            { "scan.viewTree", "ツリー表示" },
            { "scan.viewList", "サイズ順リスト" },
            { "scan.selectAll", "すべて選択" },
            { "scan.selectNone", "選択解除" },
            { "scan.expandAll", "すべて展開" },
            { "scan.collapseAll", "すべて折りたたむ" },
            { "scan.search", "フィルタ (パス/拡張子)" },
            { "scan.extBreakdown", "拡張子別の容量内訳 (上位)" },
            { "scan.archiveButton", "選択したアセットを ZIP 圧縮して退避" },

            { "scan.unsavedWarningTitle", "未保存のシーンがあります" },
            { "scan.unsavedWarningBody", "未保存の変更がある場合、現在の Hierarchy 基準でスキャンされますが、先にシーンを保存することを推奨します。そのまま続行しますか？" },
            { "scan.confirmArchiveTitle", "圧縮・退避の確認" },
            { "scan.confirmArchiveBody", "{0}件 ({1}) のアセットを\n{2}\nへ .meta ごと ZIP 圧縮し、Assets から退避します。\n\n復元タブからワンクリックで元に戻せます。実行しますか？" },
            { "scan.confirmPngSummary", "\n\n【PNG 処理設定】圧縮: {0} / 最大解像度: {1}" },
            { "scan.archiveSuccessTitle", "圧縮完了" },
            { "scan.archiveSuccessBody", "{0}件のアセットを {1} 個の ZIP に圧縮しました。\n元サイズ: {2} → ZIPサイズ: {3}\n節約容量: {4} ({5:0.0}%)" },
            { "scan.archiveSuccessPngStats", "\nPNG 最適化: 高圧縮 {0}件 / 解像度縮小 {1}件" },
            { "scan.archiveFailedTitle", "圧縮エラー" },

            { "restore.refresh", "アーカイブ一覧を再読込" },
            { "restore.openFolder", "保存フォルダを開く" },
            { "restore.empty", "アーカイブはまだありません。({0})" },
            { "restore.infoBanner", "「まるごと復元」またはツリーで選んだ項目だけの「選択項目を復元」をワンクリックで実行できます。元のパスと .meta (GUID) ごと復元されます。" },
            { "restore.restoreAll", "まるごと復元" },
            { "restore.restoreSelected", "選択項目を復元 ({0}件)" },
            { "restore.deleteZip", "ZIP を削除" },
            { "restore.showContents", "中身を見る / 部分復元" },
            { "restore.hideContents", "閉じる" },
            { "restore.archiveMeta", "作成日時: {0} | グループ: {1} | ファイル数: {2}件 | 元: {3} → ZIP: {4} (削減: {5})" },
            { "restore.pngTranscodedBadge", "[PNG高圧縮/縮小を含む — ツールからワンクリックで .png 復元]" },
            { "restore.pngDownscaledBadge", "[PNG縮小済みデータを含む — ワンクリックで復元可能]" },
            { "restore.conflictTitle", "既存ファイルとの衝突を検出" },
            { "restore.conflictBody", "復元先に同名のファイルが {0}件 すでに存在します。\nどう処理しますか？" },
            { "restore.conflictOverwrite", "上書き復元" },
            { "restore.conflictSkip", "既存をスキップして復元" },
            { "restore.cancel", "キャンセル" },
            { "restore.ok", "実行" },
            { "restore.successTitle", "復元完了" },
            { "restore.successBody", "{0}件のアセットを元の場所と .meta ごと復元しました。（スキップ: {1}件）" },
            { "restore.failedTitle", "復元エラー" },
            { "restore.deleteZipConfirmTitle", "アーカイブ ZIP の削除" },
            { "restore.deleteZipConfirmBody", "このアーカイブを削除しますか？削除するとこの ZIP からは復元できなくなります。\n\n{0}" },

            { "settings.general", "基本設定" },
            { "settings.language", "表示言語 (Language)" },
            { "settings.archiveDir", "アーカイブ保存フォルダ (プロジェクトルート基準)" },
            { "settings.compressionLevel", "ZIP 圧縮レベル" },
            { "settings.protectScenes", "他の .unity シーンファイル自体を常に保護" },
            { "settings.deleteEmptyFolders", "退避後に空になったフォルダを整理する (復元時に自動再作成)" },
            { "settings.deleteZipOnFullRestore", "まるごと復元が成功したら元 ZIP を自動削除する" },
            { "settings.warnUnsaved", "未保存シーンがある場合に警告する" },
            { "settings.minSizeKb", "対象にする最小ファイルサイズ (KB, 0=すべて)" },

            { "settings.pngSection", "PNG 圧縮・縮小設定" },
            { "settings.pngQuality", "PNG 高圧縮時の JPEG 品質 (推奨: 90〜95)" },
            { "settings.protectNormalMaps", "Normal Map (法線マップ) は高圧縮せず無劣化で保護する (推奨)" },

            { "settings.exclusions", "ユーザー除外設定 (常に保護)" },
            { "settings.excludedFolders", "除外フォルダ (Assets/...)" },
            { "settings.addFolder", "フォルダを追加" },
            { "settings.excludedExtensions", "除外拡張子 (例: .unitypackage)" },
            { "settings.addExtension", "追加" },
            { "settings.builtinProtection", "組み込みの VRC 破損防止保護ルール (常に有効)" },
            { "settings.builtinFolders", "常時保護フォルダ: " },
            { "settings.builtinExtensions", "常時保護拡張子: " },
            { "settings.reset", "設定を初期化" },

            { "batch.infoBanner", "VCC / ALCOM・Unity Hub・追加フォルダから PC 内の Unity プロジェクトを自動検出し、VRC Asset Compresser の一括導入・更新や、バックグラウンドでの順番一括圧縮を実行できます。" },
            { "batch.scanRoots", "追加のスキャン対象フォルダ (プロジェクトの親フォルダ)" },
            { "batch.addFolder", "フォルダを追加..." },
            { "batch.refreshProjects", "PC 内のプロジェクトを再検索" },
            { "batch.options", "一括圧縮時の適用ルール" },
            { "batch.scopePolicy", "別プロジェクトスキャン時の保護範囲" },
            { "batch.scopePolicy.allScenes", "プロジェクト内の全シーン (.unity) で使用中を保護 (推奨・安全)" },
            { "batch.scopePolicy.lastScene", "最後に開いていたシーンのみ保護 (シーンが無い場合はスキップ)" },
            { "batch.projectCount", "検出されたプロジェクト: {0}件 (選択中: {1}件)" },
            { "batch.noProjects", "プロジェクトが見つかりませんでした。「追加のスキャン対象フォルダ」からアバターを保存している親フォルダを追加するか、VCC/Unity Hub の設定を確認してください。" },
            { "batch.openFolder", "開く" },
            { "batch.badge.notInstalled", "[未導入]" },
            { "batch.badge.installed", "[導入済 v{0}]" },
            { "batch.badge.upm", "[UPM/VPM]" },
            { "batch.badge.current", "[現在のプロジェクト]" },
            { "batch.badge.locked", "[他Unityで開いています]" },
            { "batch.badge.incompatible", "[Unity {0} 非対応]" },
            { "batch.installOnlyBtn", "ツールのみ一括導入・更新 ({0}件)" },
            { "batch.installAndCompressBtn", "ツール導入＋順番に一括自動圧縮 ({0}件)" },
            { "batch.stopBtn", "現在のプロジェクト完了後に中断" },
            { "batch.stopping", "中断予約中（現在のプロジェクト完了後に停止します）..." },
            { "batch.progress", "実行中 ({0}/{1}): {2}" },
            { "batch.installResultTitle", "一括導入・更新 完了" },
            { "batch.installResultBody", "{0}件 のプロジェクトへツールを導入・更新しました。（失敗: {1}件）" },
            { "batch.confirmBatchTitle", "全プロジェクト一括自動圧縮の確認" },
            { "batch.confirmBatchBody", "選択した {0}件 のプロジェクトへ最新ツールを導入・更新したあと、バックグラウンドで順番に未使用アセットを圧縮・退避します。\n\n※ 他の Unity で開いているプロジェクトは安全のためスキップされます。\n※ 現在のプロジェクトも別のタブ（スキャン & 圧縮）から直接実行できます。\n\n実行しますか？" },
            { "batch.doneTitle", "一括自動圧縮 完了" },
            { "batch.doneBody", "処理完了！\n成功: {0}件 / 未使用なし・スキップ: {1}件 / 失敗: {2}件\nアーカイブしたファイル数: {3}件\n合計削減容量 (元 - ZIP): {4}" },
            { "batch.vpmTip", "補足: VCC / ALCOM の Custom Repository に vpm.json を登録すると、今後作る新規プロジェクトにも VCC 画面からワンクリック追加できます。" },
            { "batch.copyVpmUrl", "VPM リポジトリ URL をコピー" }
        };

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "window.title", "VRC Asset Compresser" },
            { "tab.scan", "Scan & Archive" },
            { "tab.restore", "Restore" },
            { "tab.settings", "Settings" },
            { "tab.batch", "Multi-Project" },

            { "scan.scope", "Used Asset Detection Scope" },
            { "scan.scope.active", "Active Scene Hierarchy (Recommended)" },
            { "scan.scope.loaded", "All Loaded Scenes Hierarchy" },
            { "scan.scope.allScenes", "All Project Scenes (.unity)" },
            { "scan.scope.selected", "Selected Hierarchy Objects Only" },

            { "scan.splitMode", "ZIP Archive Mode" },
            { "scan.splitMode.single", "Single ZIP per run" },
            { "scan.splitMode.folder", "Split ZIP by top-level Assets folder" },

            { "scan.pngMode", "PNG Compression Mode" },
            { "scan.pngMode.lossless", "Lossless (Raw PNG, fastest)" },
            { "scan.pngMode.lossy", "High-Compression PNG (Near-lossless quality, max savings)" },

            { "scan.maxRes", "PNG Max Resolution Downscale" },
            { "scan.maxRes.original", "Original (No resize)" },
            { "scan.maxRes.2048", "Max 2048px (4K -> 2K)" },
            { "scan.maxRes.1024", "Max 1024px (1K)" },
            { "scan.maxRes.512", "Max 512px" },

            { "scan.button", "Scan Unused Assets" },
            { "scan.infoBanner", "To keep VRChat SDK uploads intact, all indirect Hierarchy dependencies (Materials, Textures, Animators, Expression Menus, Prefabs, etc.) plus scripts, shaders, and Editor/Resources/Plugins folders are automatically protected." },
            { "scan.noResult", "Click 'Scan Unused Assets' to preview files that can be safely archived." },
            { "scan.emptyUnused", "No unused candidate assets were found." },

            { "scan.summary", "Total: {0} | Used/Protected: {1} | Candidates: {2} ({3})" },
            { "scan.selectedSummary", "Checked: {0} files ({1})" },
            { "scan.viewTree", "Tree View" },
            { "scan.viewList", "Size List" },
            { "scan.selectAll", "Select All" },
            { "scan.selectNone", "Select None" },
            { "scan.expandAll", "Expand All" },
            { "scan.collapseAll", "Collapse All" },
            { "scan.search", "Filter (path / ext)" },
            { "scan.extBreakdown", "Size Breakdown by Extension (Top)" },
            { "scan.archiveButton", "Compress & Archive Selected Assets" },

            { "scan.unsavedWarningTitle", "Unsaved Scene Changes" },
            { "scan.unsavedWarningBody", "You have unsaved scene changes. Saving first is recommended before archiving. Continue anyway?" },
            { "scan.confirmArchiveTitle", "Confirm Archive" },
            { "scan.confirmArchiveBody", "Compress {0} assets ({1}) with their .meta files into:\n{2}\nand remove originals from Assets?\n\nYou can restore them in one click from the Restore tab." },
            { "scan.confirmPngSummary", "\n\n[PNG Options] Mode: {0} / Max Res: {1}" },
            { "scan.archiveSuccessTitle", "Archive Completed" },
            { "scan.archiveSuccessBody", "Archived {0} assets into {1} ZIP file(s).\nOriginal: {2} -> ZIP: {3}\nSaved: {4} ({5:0.0}%)" },
            { "scan.archiveSuccessPngStats", "\nPNG Optimization: Transcoded {0} / Resized {1}" },
            { "scan.archiveFailedTitle", "Archive Failed" },

            { "restore.refresh", "Refresh Archives" },
            { "restore.openFolder", "Open Archive Folder" },
            { "restore.empty", "No archives found yet. ({0})" },
            { "restore.infoBanner", "Restore an entire archive or only selected files/folders in one click with original paths and .meta (GUID) files intact." },
            { "restore.restoreAll", "Restore All" },
            { "restore.restoreSelected", "Restore Selected ({0})" },
            { "restore.deleteZip", "Delete ZIP" },
            { "restore.showContents", "Inspect / Partial Restore" },
            { "restore.hideContents", "Hide" },
            { "restore.archiveMeta", "Created: {0} | Group: {1} | Files: {2} | Original: {3} -> ZIP: {4} (Saved: {5})" },
            { "restore.pngTranscodedBadge", "[Includes transcoded/resized PNGs — one-click restore reconstructs .png]" },
            { "restore.pngDownscaledBadge", "[Includes downscaled PNGs — one-click restore supported]" },
            { "restore.conflictTitle", "Existing File Conflicts Detected" },
            { "restore.conflictBody", "{0} file(s) already exist at the restore destination.\nHow would you like to proceed?" },
            { "restore.conflictOverwrite", "Overwrite Existing" },
            { "restore.conflictSkip", "Skip Existing" },
            { "restore.cancel", "Cancel" },
            { "restore.ok", "Proceed" },
            { "restore.successTitle", "Restore Completed" },
            { "restore.successBody", "Restored {0} asset(s) with their original paths and .meta files. (Skipped: {1})" },
            { "restore.failedTitle", "Restore Failed" },
            { "restore.deleteZipConfirmTitle", "Delete Archive ZIP" },
            { "restore.deleteZipConfirmBody", "Delete this archive ZIP? You will no longer be able to restore from it.\n\n{0}" },

            { "settings.general", "General" },
            { "settings.language", "UI Language" },
            { "settings.archiveDir", "Archive Folder (relative to project root)" },
            { "settings.compressionLevel", "ZIP Compression Level" },
            { "settings.protectScenes", "Always protect other .unity scene files" },
            { "settings.deleteEmptyFolders", "Clean up empty folders after archiving (auto-recreated on restore)" },
            { "settings.deleteZipOnFullRestore", "Automatically delete ZIP after a full restore succeeds" },
            { "settings.warnUnsaved", "Warn if there are unsaved scene changes" },
            { "settings.minSizeKb", "Minimum file size to include (KB, 0 = all)" },

            { "settings.pngSection", "PNG Compression & Resize Settings" },
            { "settings.pngQuality", "PNG High-Compression JPEG Quality (Recommended: 90-95)" },
            { "settings.protectNormalMaps", "Protect Normal Maps from lossy compression (Recommended)" },

            { "settings.exclusions", "User Exclusions (Always Protected)" },
            { "settings.excludedFolders", "Excluded Folders (Assets/...)" },
            { "settings.addFolder", "Add Folder" },
            { "settings.excludedExtensions", "Excluded Extensions (e.g. .unitypackage)" },
            { "settings.addExtension", "Add" },
            { "settings.builtinProtection", "Built-in VRC Safety Rules (Always Active)" },
            { "settings.builtinFolders", "Protected folders: " },
            { "settings.builtinExtensions", "Protected extensions: " },
            { "settings.reset", "Reset to Defaults" },

            { "batch.infoBanner", "Automatically discovers Unity projects from VCC / ALCOM, Unity Hub, and custom parent folders so you can bulk-install/update VRC Asset Compresser or sequentially auto-compress all projects in the background." },
            { "batch.scanRoots", "Additional Scan Parent Folders" },
            { "batch.addFolder", "Add Folder..." },
            { "batch.refreshProjects", "Rescan PC Projects" },
            { "batch.options", "Batch Compression Options" },
            { "batch.scopePolicy", "Protection Scope for Other Projects" },
            { "batch.scopePolicy.allScenes", "Protect assets used by ANY .unity scene (Recommended, safest)" },
            { "batch.scopePolicy.lastScene", "Protect last active scene only (Skip if no scene)" },
            { "batch.projectCount", "Discovered Projects: {0} (Selected: {1})" },
            { "batch.noProjects", "No projects found. Add a parent folder containing your Unity projects above or verify VCC/Unity Hub settings." },
            { "batch.openFolder", "Open" },
            { "batch.badge.notInstalled", "[Not Installed]" },
            { "batch.badge.installed", "[Installed v{0}]" },
            { "batch.badge.upm", "[UPM/VPM]" },
            { "batch.badge.current", "[Current Project]" },
            { "batch.badge.locked", "[Open in Another Unity]" },
            { "batch.badge.incompatible", "[Unsupported Unity {0}]" },
            { "batch.installOnlyBtn", "Install / Update Tool Only ({0})" },
            { "batch.installAndCompressBtn", "Install + Batch Auto-Compress ({0})" },
            { "batch.stopBtn", "Stop After Current Project" },
            { "batch.stopping", "Stopping after current project completes..." },
            { "batch.progress", "Running ({0}/{1}): {2}" },
            { "batch.installResultTitle", "Bulk Install / Update Complete" },
            { "batch.installResultBody", "Installed/updated tool in {0} project(s). (Failed: {1})" },
            { "batch.confirmBatchTitle", "Confirm Multi-Project Batch Compression" },
            { "batch.confirmBatchBody", "Install/update the tool in {0} selected project(s) and sequentially archive unused assets in the background?\n\n* Projects open in another Unity instance are skipped safely.\n* You can compress the current project directly from the Scan & Archive tab.\n\nProceed?" },
            { "batch.doneTitle", "Multi-Project Batch Complete" },
            { "batch.doneBody", "Batch finished!\nSucceeded: {0} | No Unused / Skipped: {1} | Failed: {2}\nTotal Archived Files: {3}\nTotal Saved Disk Space: {4}" },
            { "batch.vpmTip", "Tip: Add vpm.json as a Custom Repository in VCC / ALCOM so future projects can install VRC Asset Compresser in one click." },
            { "batch.copyVpmUrl", "Copy VPM Repository URL" }
        };

        public static string Get(UiLanguage language, string key)
        {
            Dictionary<string, string> table = language == UiLanguage.English ? En : Ja;
            if (table.TryGetValue(key, out string value))
            {
                return value;
            }

            if (En.TryGetValue(key, out string fallback))
            {
                return fallback;
            }

            return key;
        }

        public static string Format(UiLanguage language, string key, params object[] args)
        {
            return string.Format(Get(language, key), args);
        }
    }
}
