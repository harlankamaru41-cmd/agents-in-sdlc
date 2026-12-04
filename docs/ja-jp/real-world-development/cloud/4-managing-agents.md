---
title: "演習 4 - エージェントの監視と管理"
authors:
  - geektrainer
lastUpdated: 2026-06-30
---

これまでの演習で、ユーザー エクスペリエンスの改善と機能追加を目的に、Copilot cloud agent に 3 つのタスクを依頼しました。cloud agent は非同期かつ自律的に動作しますが、タスクの進行状況を監視することも重要です。

cloud agent に割り当てたタスクを管理する方法はいくつかあります。たとえば、GitHub.com の[エージェント ページ][agents-page]では、オープンなプルリクエスト (PR) があるすべてのエージェント タスクを確認できます。実行内容を確認したり、進行中のセッションに指示を出したりできます。

このレッスンでは、次の操作を行います。

- エージェント ページで cloud agent のタスクを監視します。
- 進行中のセッションを誘導し、機能を追加するよう依頼します。

## シナリオ

エージェントにハイ コントラスト モードの作成を依頼した後、チームはライト モードも追加するよい機会だと考えました。サイトのスタイル更新と切り替え機能を実装しているところなので、ライト モードも含めるのが合理的です。エージェントの作業を誘導し、ハイ コントラスト モードに加えてライト モードも作成してもらいます。

## Copilot cloud agent のタスクを確認する

Copilot cloud agent に割り当てたすべてのタスクの現在の状態を確認しましょう。

1. [Copilot agents ページ](https://github.com/copilot/agents)を開きます。
2. メイン ペインと左ペインの両方に表示されるタスクの一覧を確認します。次のような Copilot に割り当てたタスクが表示されます。
    - コードベースのドキュメントを更新する
    - ゲームを変更するための API を生成する
    - Web サイトにハイ コントラスト モードを追加する
3. 実行中のタスクを選択し、Copilot が実行した操作を確認します。たとえば、次のような操作が含まれます。
    - リポジトリからコードをチェックアウトする
    - Copilot が作業する環境を作成する
    - MCP サーバーをセットアップする
    - 割り当てられたタスクを完了するためのさまざまな手順を実行する

> [!NOTE]
> 表示される手順は、Copilot の作業状況や採用した方法によって異なります。

4. 右側に表示されるプルリクエスト (PR) ペインも確認します。ここから PR と変更されたファイルを確認し、作業をさらに監視できます。

## cloud agent を誘導する

実行中のタスクを確認できたので、ハイ コントラスト モードの作業中にライト モードの切り替えも追加するよう Copilot に依頼します。

1. ハイ コントラスト モードの追加に関連するセッションを選択します。正確なタイトルは Copilot が付けた名前や作業状況によって異なります。

    ![mission control のアクセシビリティ セッション](../../../_images/ex6-accessibility-session.png)

2. セットアップが完了し、作業が始まったことを示すメッセージが表示されるまで、数分間セッションを確認します。
3. **Steer active session while Copilot is working** ダイアログに、次のプロンプトを入力します。

    ```plaintext
    While we are working on a high contrast mode, let's also add a light mode. There should be a switch for this mode as well where users can select their desired display mode.
    ```

    ![Copilot が作業中のアクティブ セッションに指示するダイアログが強調表示された agents ページの画面](../../../_images/ex6-steer-cloud-agent-task.png)

4. <kbd>Enter</kbd> を押してプロンプトを送信します。
5. Copilot がプロンプトを受け取り、作業に取り込む様子を確認します。

## Copilot に作業を続けてもらう

前と同じように、Copilot が更新されたタスクに取り組みます。メッセージを送信した時点で実行していた手順が終わると、新しい依頼が作業に取り込まれます。

今回も完了まで数分かかります。その間、これまでに学んだことを振り返ってみましょう。

## まとめと次のステップ

このレッスンでは、Copilot cloud agent のタスクを監視し、誘導するための中心的な場所である Copilot agents ページを確認しました。mission control では、実行中と完了済みのタスクを追跡し、作業内容を確認し、進行中のタスクに指示を加えられます。

次の操作を行いました。

- mission control と agents ページを確認して、cloud agent のタスクを監視しました。
- 進行中のセッションに指示を追加し、機能をリクエストしました。

Copilot がアクセシビリティ機能を作成している間に、Copilot が作成したプルリクエストを[反復改善][next-lesson]しましょう。

## リソース

- [Copilot agents ページ][agents-page]
- [カスタム エージェントについて][custom-agents]

---

| [← 前のレッスン: カスタム エージェント][previous-lesson] | [次のレッスン: Copilot の作業を反復改善する →][next-lesson] |
|:--|--:|

[previous-lesson]: ../3-custom-agents/
[next-lesson]: ../5-iterating/
[agents-page]: https://github.blog/changelog/2025-07-03-agents-page-for-copilot-coding-agent-in-public-preview
[custom-agents]: https://docs.github.com/copilot/concepts/agents/cloud-agent/about-custom-agents
