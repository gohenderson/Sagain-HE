<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:import href="http://example.com/docs/inc.xsl"/>
  <xsl:output omit-xml-declaration="yes"/>
  <xsl:template match="/">
    <out source="{name(*)}">
      <xsl:for-each select="'http://example.com/docs/d.xml', 'urn:example:doc', 'http://example.com/a/b/suffix.xml',
                            'http://example.com/next.xml', 'http://example.org/x.xml', 'https://example.com/docs/d.xml'">
        <doc href="{.}" root="{name(doc(.)/*)}" uri="{document-uri(doc(.))}"/>
      </xsl:for-each>
      <text><xsl:value-of select="unparsed-text('http://example.com/docs/t.txt')"/></text>
      <xsl:call-template name="inc"/>
    </out>
  </xsl:template>
</xsl:stylesheet>
