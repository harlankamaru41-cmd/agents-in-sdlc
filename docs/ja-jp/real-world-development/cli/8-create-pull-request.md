---
title: "レッスン 8 - 機能 PR を作成してマージする"
description: "絞り込み機能、命令、スキルの更新、QA プロファイル、テストをまとめてレビューし、PR を作成して Agent Merge を使います。"
authors:
  - geektrainer
lastUpdated: 2026-09-18
---

絞り込みの実装、命令の更新、スキルの更新、品質保証 (QA) プロファイル、テストは、すべて 1 つのブランチに保存されています。まとめてレビューし、プルリクエストを作成しましょう。星評価のプルリクエスト (PR) は自分でマージしましたが、今回は **Agent Merge** にプロセスを管理してもらいます。

> [!NOTE]
> 通常は機能、命令の更新、スキルの更新、QA エージェントをいくつかの PR に分けます。このワークショップを効率よく進めるため、絞り込みと品質ワークフローを 1 つの会話とブランチで進め、1 つの PR にまとめました。

このレッスンでは、次の操作を行います。

- Agent Merge とは何か、マージ ライフサイクルを自動化する方法を確認します。
- 機能の全変更と検証の根拠を確認します。
- 絞り込み機能の PR を作成します。
- レビューを完了してから Agent Merge を有効にし、PR がマージされたことを確認します。

## シナリオ

絞り込み機能の作業では、Copilot を使って機能を計画、実装、検証しました。Tailspin Toys では、開発者がマージを許可する権限を保ったまま、残りの PR 作業を自動化したいと考えています。

## Agent Merge とは

**Agent Merge** は、プルリクエストをマージ可能な状態にするための残りの作業を自動化します。有効にすると、Copilot は PR を妨げている問題（失敗した継続的インテグレーション (CI) チェックの修正、レビュー コメントへの対応、必要なリベースなど）に取り組みます。その後、リポジトリで許可されていれば、GitHub の自動マージを有効にします。

これまでは自分で **Merge pull request** を選択していました。Agent Merge にその役割を任せることもできます。Agent Merge を有効にする前に作業をレビューし、準備ができていることを確認してください。

## Agent Merge を使って PR を管理する

コードの作成が終わったので、まとめてレビューし、PR を作成して、残りのプロセスを Agent Merge に任せます。

1. codespace に戻ります。
2. `/agent` を入力してエージェント ダイアログを開きます。
3. 選択肢から **Default** を選び、<kbd>Enter</kbd> を押します。
4. `/pr create` コマンドを使って新しい PR を作成します。
5. `/pr agentmerge` を使って Agent Merge を有効にします。
6. Copilot が PR の継続的インテグレーションを監視します。すべて成功すると、マージが実行されます。
7. Copilot が「PR #14 was squash-merged successfully.」などのメッセージを表示したことを確認します。

> [!IMPORTANT]
> Agent Merge は、必須の承認、ブランチ保護、マージ キュー、リポジトリの設定、不足している権限を回避しません。処理がブロックされた場合は、報告された理由を確認し、リポジトリで許可されている通常の方法でレビュー済みのマージを手動で完了してください。

## まとめと次のステップ

コードの生成、テスト、検証、プルリクエストの処理など、開発プロセスの一部を自動化しました。具体的には、次の操作を行いました。

- Agent Merge とは何か、マージ ライフサイクルを自動化する方法を確認しました。
- 機能の全変更と検証の根拠を確認しました。
- 絞り込み機能の PR を作成しました。
- レビューを完了してから Agent Merge を有効にし、PR がマージされたことを確認しました。

次は、コンテキスト、モデル、共有、cloud agent への任意の委任に使える Copilot CLI の便利な[スラッシュ コマンドを確認します][next-lesson]。

## リソース

- [Copilot CLI でプルリクエストを管理する][manage-prs]
- [Copilot CLI コマンド リファレンス][cli-reference]

[previous-lesson]: ../7-qa-agent/
[next-lesson]: ../9-cli-power-tools/
[manage-prs]: https://docs.github.com/copilot/how-tos/copilot-cli/use-copilot-cli/manage-pull-requests
[cli-reference]: https://docs.github.com/copilot/reference/copilot-cli-reference/cli-command-reference
