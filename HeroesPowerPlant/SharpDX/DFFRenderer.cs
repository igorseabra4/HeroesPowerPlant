using HeroesONE_R.Structures;
using HeroesONE_R.Structures.Subsctructures;
using HeroesPowerPlant.LayoutEditor;
using RenderWareFile;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace HeroesPowerPlant
{
    public class DFFRenderer
    {
        private MainForm.MainForm mainForm;

        public HashSet<string> filePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ObjectDFFNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, RenderWareModelFile> DFFModels = new Dictionary<string, RenderWareModelFile>(StringComparer.OrdinalIgnoreCase);

        public DFFRenderer(MainForm.MainForm mainForm)
        {
            this.mainForm = mainForm;
        }

        public void Dispose()
        {
            foreach (RenderWareModelFile r in DFFModels.Values)
                foreach (SharpMesh mesh in r.meshList)
                    mesh.Dispose();
        }

        public void AddDFFFiles(IEnumerable<string> fileNames)
        {
            List<string> missingFiles = new List<string>();
            List<string> loadedFiles = new List<string>();
            List<RenderWareModelFile> newModels = new List<RenderWareModelFile>();
            HashSet<string> objectDFFNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectEntry o in LayoutEditorSystem.GetAllObjectEntries())
                if (o.ModelNames != null)
                    foreach (string[] s2 in o.ModelNames)
                        foreach (string s in s2)
                            objectDFFNames.Add(s);

            foreach (string s in new List<string>(fileNames))
            {
                if (!File.Exists(s))
                {
                    missingFiles.Add(s);
                    continue;
                }

                loadedFiles.Add(s);
                AddDFFFiles(s, objectDFFNames, null, newModels);
            }

            InvokeOnMainForm(() =>
            {
                ObjectDFFNames.UnionWith(objectDFFNames);
                filePaths.UnionWith(loadedFiles);
                AddModels(newModels);

                foreach (var v in mainForm.LayoutEditors)
                    v.UpdateAllMatrices();

                mainForm.ReapplyTextures();
            });

            if (missingFiles.Count > 0)
            {
                MessageBox.Show("Missing models:\n" + string.Join(Environment.NewLine, missingFiles), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void InvokeOnMainForm(Action action)
        {
            if (mainForm.InvokeRequired)
                mainForm.Invoke(action);
            else
                action();
        }

        private void AddDFFFiles(string fileName, HashSet<string> objectDFFNames, HashSet<string> onlyNames, List<RenderWareModelFile> newModels)
        {
            byte[] dataBytes = File.ReadAllBytes(fileName);
            foreach (var j in Archive.FromONEFile(ref dataBytes).Files)
                AddDFF(j, objectDFFNames, onlyNames, newModels);
        }

        private void AddDFF(ArchiveFile j, HashSet<string> objectDFFNames, HashSet<string> onlyNames, List<RenderWareModelFile> newModels)
        {
            if (objectDFFNames.Contains(j.Name))
            {
                if (onlyNames != null && !onlyNames.Contains(j.Name))
                    return;

                RenderWareModelFile d = new RenderWareModelFile(j.Name);
                byte[] dffData = j.DecompressThis();

                try
                {
                    d.SetForRendering(mainForm.renderer.Device, ReadFileMethods.ReadRenderWareFile(dffData), dffData);
                    newModels.Add(d);
                }
                catch (Exception ex)
                {
                    // TODO: Investigate RenderWareFile failing to open certain DFFs.
                    MessageBox.Show($"RenderWareFile: Failed to open DFF model file; {j.Name} | Exception Message: {ex.Message}");
                }
            }
            else if (onlyNames == null && Path.GetExtension(j.Name).ToLower().Equals(".txd"))
            {
                try
                {
                    byte[] txdData = j.DecompressThis();

                    mainForm.LoadTexturesFromTXD(txdData);
                }
                catch (Exception ex)
                {
#if DEBUG
                    MessageBox.Show("Unable to load textures from TXD: " + ex.Message);
#endif
                }
            }
        }

        private void AddModels(List<RenderWareModelFile> newModels)
        {
            foreach (RenderWareModelFile d in newModels)
            {
                if (DFFModels.ContainsKey(d.fileName))
                {
                    foreach (SharpMesh mesh in DFFModels[d.fileName].meshList)
                        mesh.Dispose();

                    DFFModels[d.fileName] = d;
                }
                else
                {
                    DFFModels.Add(d.fileName, d);
                }
            }
        }

        public void ClearSpecificObjectONEFile(string objectOneFileNameToClear)
        {
            filePaths.Remove(objectOneFileNameToClear);

            HashSet<string> removedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            byte[] dataBytes = File.ReadAllBytes(objectOneFileNameToClear);
            foreach (var j in Archive.FromONEFile(ref dataBytes).Files)
            {
                if (DFFModels.ContainsKey(j.Name))
                {
                    foreach (SharpMesh mesh in DFFModels[j.Name].meshList)
                        mesh.Dispose();
                    DFFModels.Remove(j.Name);
                    removedNames.Add(j.Name);
                }
            }

            if (removedNames.Count > 0)
            {
                List<RenderWareModelFile> restoredModels = new List<RenderWareModelFile>();
                foreach (string s in filePaths)
                    if (File.Exists(s))
                        AddDFFFiles(s, ObjectDFFNames, removedNames, restoredModels);
                AddModels(restoredModels);
            }

            foreach (var v in mainForm.LayoutEditors)
                v.UpdateAllMatrices();
        }

        public void ClearObjectONEFiles()
        {
            Dispose();

            filePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ObjectDFFNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            DFFModels = new Dictionary<string, RenderWareModelFile>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
