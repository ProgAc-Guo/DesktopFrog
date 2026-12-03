# 在 GitHub 上传项目

## 首次上传

1. 登录 GitHub，打开 [创建仓库](https://github.com/new)。选个人账户，填写仓库名和描述，公开开源项目请选择 **Public**。
2. 已经准备好 `README.md`、`LICENSE` 和 `.gitignore` 时，创建仓库前可以把对应的自动生成选项留空。
3. 在新仓库的 **Quick setup** 区域点 **uploading an existing file**。在已有文件的仓库中，改用 **Add file → Upload files**。
4. 选中仓库目录里的源码、构建脚本、文档和示例素材。提交前核对上传列表，确认没有本机音乐、参考视频或打包后的本地版程序。浏览器上传单个文件的上限为 25 MiB。
5. 填写提交说明，点 **Commit changes**。回到 **Code** 页确认 README 正常显示，文件列表包含 `LICENSE` 和构建所需文件。

[GitHub 创建仓库文档](https://docs.github.com/en/repositories/creating-and-managing-repositories/creating-a-new-repository) · [GitHub 网页上传文档](https://docs.github.com/en/repositories/working-with-files/managing-files/adding-a-file-to-a-repository)

## 后续更新

少量文件可继续使用网页上传。经常更新时，可以克隆仓库，在本地修改并构建验证后，再用 `git add`、`git commit` 和 `git push` 提交。
